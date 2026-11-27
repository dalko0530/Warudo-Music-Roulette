namespace DonationRoulette;

public static class DonationBridge
{
    // UTF-16 length framing is deliberately independent of JSON escaping and delimiter contents.
    public static Donation Parse(string? message,string? eventId)
    {
        if(message==null||message.Length>8192||string.IsNullOrWhiteSpace(eventId)||eventId.Length>100)throw new ArgumentException("후원 메시지 크기·식별자 오류");
        var fields=message.Split('|',5);
        if(fields.Length!=5||fields[0] is not ("DR1" or "DRT1")||fields[1] is not ("soop" or "chzzk")||!long.TryParse(fields[2],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var amount)||amount<1||!int.TryParse(fields[3],out var length)||length<0||length>fields[4].Length)throw new ArgumentException("후원 메시지 형식 오류");
        var donor=fields[4][..length];var nickname=fields[4][length..];
        return new(fields[1],"bridge:"+eventId,string.IsNullOrEmpty(nickname)?"익명":nickname,amount,fields[1]=="soop"?"별풍선":"원",fields[0]=="DRT1",string.IsNullOrEmpty(donor)?null:donor,EventIdSource:"local-delivery",RawPayload:message);
    }
    public const string Html="""
<!doctype html><html lang="ko"><meta charset="utf-8"><title>후원 수신 브리지</title><body><p id="status">수신 준비 중</p><script>
const token=location.hash.slice(1);
const status=document.getElementById('status');let db,working=false,ready=false;
const request=indexedDB.open('warudo-donation-bridge-v1',1);
request.onupgradeneeded=()=>request.result.createObjectStore('pending',{keyPath:'id'});
request.onsuccess=()=>{db=request.result;ready=true;status.textContent='후원 브리지 준비 완료 (플랫폼 로그인 여부 미확인)';flush();};
request.onerror=()=>{status.textContent='브라우저 영구 저장 오류 — 수신 브리지 사용 중지';};
function receive(event){
 const raw=event.detail;if(typeof raw!=='string'||(!raw.startsWith('DR1|')&&!raw.startsWith('DRT1|')))return;
 if(!ready){status.textContent='브리지 준비 전 후원 도착 — 운영자 확인 필요';return;}
 const id=Array.from(crypto.getRandomValues(new Uint8Array(16)),b=>b.toString(16).padStart(2,'0')).join('');
 const tx=db.transaction('pending','readwrite');tx.objectStore('pending').add({id,message:raw});
 tx.oncomplete=flush;tx.onerror=()=>status.textContent='후원 브리지 저장 실패 — 운영자 확인 필요';
}
window.WARUDO_API=window.WARUDO_API||{};
window.WARUDO_API.onEvent=window.WARUDO_API.onEvent||new EventTarget();
let target;
function attach(){const next=window.WARUDO_API&&window.WARUDO_API.onEvent;if(next&&next!==target){if(target)target.removeEventListener('message',receive);target=next;target.addEventListener('message',receive);}}
attach();setInterval(attach,250);
async function flush(){
 if(!ready||working)return;working=true;
 try{
  const all=await new Promise((resolve,reject)=>{const r=db.transaction('pending').objectStore('pending').getAll(undefined,100);r.onsuccess=()=>resolve(r.result);r.onerror=reject;});
  for(const item of all){
   const response=await fetch('/bridge/donation',{method:'POST',headers:{'Content-Type':'application/json','X-Bridge-Key':token},body:JSON.stringify({Id:item.id,Message:item.message})});
   if(!response.ok)throw Error('수신 저장 실패: '+response.status);
   await new Promise((resolve,reject)=>{const tx=db.transaction('pending','readwrite');tx.objectStore('pending').delete(item.id);tx.oncomplete=resolve;tx.onerror=reject;});
  }
  await fetch('/bridge/heartbeat',{method:'POST',headers:{'X-Bridge-Key':token}});
  status.textContent='후원 전달 경로 연결됨 — 플랫폼 연결은 Warudo에서 확인';
 }catch(e){status.textContent=e.message+' — 보관 중, 재접속 대기';}finally{working=false;}
}
setInterval(flush,1000);
</script></body></html>
""";
}
