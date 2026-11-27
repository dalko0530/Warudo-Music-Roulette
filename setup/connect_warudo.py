"""Add the roulette screens and selected donation wiring to the open Warudo scene."""
import asyncio
import ctypes
from ctypes import wintypes
import hashlib
import json
import os
from pathlib import Path
import re
from urllib.request import Request, urlopen

import websockets

LOCAL = Path(os.environ["LOCALAPPDATA"]) / "WarudoDonationRoulette"
PREFIX = "DonationRoulette - "
PLATFORMS = {
    "1": ("chzzk", "dc89999d-32a4-4f7a-9614-455c8bf3efeb", "PayAmount", "DonatorChannelId", "DonatorNickname"),
    "2": ("soop", "0f1f25e5-c7dd-49ca-8d93-e07fc71b55f7", "Count", "UserId", "UserNickname"),
}


class Blob(ctypes.Structure):
    _fields_ = [("size", wintypes.DWORD), ("data", ctypes.POINTER(ctypes.c_ubyte))]


def secret(name):
    raw = (LOCAL / (name + ".secret")).read_bytes()
    data = ctypes.create_string_buffer(raw)
    source = Blob(len(raw), ctypes.cast(data, ctypes.POINTER(ctypes.c_ubyte)))
    result = Blob()
    if not ctypes.windll.crypt32.CryptUnprotectData(
        ctypes.byref(source), None, None, None, None, 1, ctypes.byref(result)
    ):
        raise RuntimeError("Cannot read the roulette key for this Windows user.")
    free = ctypes.windll.kernel32.LocalFree
    free.argtypes = [ctypes.c_void_p]
    free.restype = ctypes.c_void_p
    try:
        return ctypes.string_at(result.data, result.size).decode("ascii")
    finally:
        free(result.data)


def read_scene(token):
    request = Request("http://localhost:19052/api/openedScene", headers={"X-Token": token})
    with urlopen(request, timeout=10) as response:
        return json.load(response)


def screen_urls(port, routes):
    urls = {}
    for route, key in routes:
        address = f"http://127.0.0.1:{port}/{route}"
        with urlopen(address, timeout=5) as response:
            version = hashlib.sha256(response.read()).hexdigest()[:12]
        urls[route] = f"{address}?v={version}#{secret(key)}"
    return urls


async def connect(token, scene, urls, platform):
    async with websockets.connect("ws://localhost:19053/", subprotocols=[token], max_size=30_000_000) as ws:
        async def call(action, data):
            await ws.send(json.dumps({"action": action, "data": data}))
            async with asyncio.timeout(15):
                while True:
                    reply = json.loads(await ws.recv())
                    if reply.get("action") == action:
                        if reply.get("error"):
                            raise RuntimeError("Warudo rejected " + action)
                        return reply.get("data")

        async def set_input(entity, port, value):
            await call("setEntityDataInputPortValue", {
                "id": entity, "port": port, "value": json.dumps(value), "broadcast": True
            })

        if platform:
            registry = await call("getNodeTypeList", {})
            available = {n["id"] for cat in registry["categories"] for n in cat["nodeTypes"]}
            if platform[1] not in available:
                raise RuntimeError("The selected donation node is unavailable. Check the installed Warudo plugin.")

        screens = {}
        graph = None
        try:
            for route, url in urls.items():
                asset = await call("addAssetOfType", {"type": "941fc894-cab8-4495-9d7a-e0826e832b96"})
                screen = screens[route] = asset["id"]
                await call("setAssetName", {"asset": screen, "name": PREFIX + route})
                size = {"x": 1024, "y": 600} if route == "roulette" else {"x": 320, "y": 180}
                for port, value in [
                    ("ContentType", {"value": 2}), ("BrowserUseHtml", False), ("BrowserUrl", url),
                    ("BrowserSize", size), ("ScreenSize", size), ("BrowserAllowTransparentBackground", True),
                    ("ReceiveLighting", False), ("AlwaysFaceCamera", route == "roulette")
                ]:
                    await set_input(screen, port, value)
                asset = next(a for a in read_scene(token)["assets"] if a["id"] == screen)
                transform = json.loads(asset["dataInputs"]["Transform"]["value"])["id"]
                position = {"x": 0, "y": 1.5, "z": 0} if route == "roulette" else dict.fromkeys("xyz", 100)
                await set_input(transform, "Position", position)
                await set_input(transform, "Scale", dict.fromkeys("xyz", .1))

            if not platform:
                return
            old_graphs = {g["id"] for g in scene["graphs"]}
            await call("addGraph", {})
            added = [g["id"] for g in read_scene(token)["graphs"] if g["id"] not in old_graphs]
            if len(added) != 1:
                raise RuntimeError("Could not identify the new blueprint.")
            graph = added[0]
            await call("setGraphEnabled", {"graph": graph, "enabled": False})
            await call("setGraphName", {"graph": graph, "name": PREFIX + "Native Donation Bridge"})

            async def node(type_id, x, y, **inputs):
                result = await call("addNodeOfType", {"graph": graph, "type": type_id, "x": x, "y": y})
                for port, value in inputs.items():
                    await set_input(result["id"], port, value)
                return result["id"]

            name, source_type, amount, donor, nickname = platform
            converter = "14382260-2d6a-455d-af98-98c45b87ff5f"
            source = await node(source_type, 0, 0)
            number = await node(converter, 300, 0)
            length = await node("261eac99-5bc6-4b85-a171-c41f22a10d63", 300, 150)
            length_text = await node(converter, 550, 150)
            payload = await node("2c042823-1eac-47a9-bff7-490691656eb5", 800, 0,
                                 InputCount=7, Input1=f"DR1|{name}|", Input3="|", Input5="|")
            sender = await node("7d21af89-ed4e-4234-99c0-8e15fadaeed4", 1150, 0,
                                Screen={"id": screens["bridge"]})
            for a, ap, b, bp in [
                (source, amount, number, "A"), (source, donor, length, "A"),
                (length, "Result", length_text, "A"), (number, "Result", payload, "Input2"),
                (length_text, "Result", payload, "Input4"), (source, donor, payload, "Input6"),
                (source, nickname, payload, "Input7"), (payload, "Result", sender, "Message")
            ]:
                if not await call("addDataConnection", dict(graph=graph, outputNode=a, outputPort=ap, inputNode=b, inputPort=bp)):
                    raise RuntimeError(f"Data connection rejected: {ap} to {bp}")
            if not await call("addFlowConnection", dict(graph=graph, outputNode=source, outputPort="Exit", inputNode=sender, inputPort="Enter")):
                raise RuntimeError("Donation flow connection rejected.")
            await call("setGraphEnabled", {"graph": graph, "enabled": True})
        except Exception:
            if graph:
                try:
                    await call("removeGraph", {"graph": graph})
                except Exception:
                    pass
            for screen in screens.values():
                try:
                    await call("removeAsset", {"asset": screen})
                except Exception:
                    pass
            raise


def main():
    log = Path(os.environ["USERPROFILE"]) / "AppData/LocalLow/HakuyaLabs/Warudo/Player.log"
    matches = re.findall(r"One Time API Auth Token: (\w+)", log.read_text(encoding="utf-8", errors="replace"))
    if not matches:
        raise RuntimeError("Open Warudo and check that the local editor API is available.")
    token = matches[-1]
    scene = read_scene(token)
    if any(str(item.get("name", "")).startswith(PREFIX) for item in scene["graphs"] + scene["assets"]):
        raise RuntimeError("Roulette items already exist in this scene. Use the existing setup or see the manual guide.")
    print("Open Warudo scene:", scene["name"])
    choice = input("Save the scene first. Add 0=Display only, 1=CHZZK, 2=SOOP. Enter cancels: ").strip()
    if choice not in ("0", *PLATFORMS):
        return
    current = read_scene(token)
    if current["name"] != scene["name"] or any(
        {item["id"] for item in current[key]} != {item["id"] for item in scene[key]}
        for key in ("assets", "graphs")
    ):
        raise RuntimeError("The scene changed. Run setup again with the intended scene open.")
    config = json.loads((LOCAL / "configuration.json").read_text(encoding="utf-8-sig"))
    routes = [("roulette", "screen")]
    if choice != "0":
        routes.append(("bridge", "bridge"))
    urls = screen_urls(config.get("Port", 18765), routes)
    asyncio.run(connect(token, scene, urls, PLATFORMS.get(choice)))
    print("Created roulette setup. Position the roulette Screen, check the dashboard connections, then save the scene.")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print("Setup failed:", str(error) if type(error) is RuntimeError else type(error).__name__)
        print("If setup changed the scene, reopen your saved copy before retrying. See docs/INSTALL.md for manual setup.")
        raise SystemExit(1)
