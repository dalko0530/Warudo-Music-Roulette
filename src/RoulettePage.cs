namespace DonationRoulette;

public static class RoulettePage
{
    public static string CacheVersion {get;}=typeof(RoulettePage).Module.ModuleVersionId.ToString("N");
    public static readonly string Html="""
<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Warudo 룰렛</title>
<style>
@font-face{font-family:Pretendard;src:url('/fonts/Regular') format('opentype');font-weight:400;font-display:swap}@font-face{font-family:Pretendard;src:url('/fonts/SemiBold') format('opentype');font-weight:600;font-display:swap}@font-face{font-family:Pretendard;src:url('/fonts/Bold') format('opentype');font-weight:700;font-display:swap}@font-face{font-family:Pretendard;src:url('/fonts/ExtraBold') format('opentype');font-weight:800;font-display:swap}
*{box-sizing:border-box}body{margin:0;background:transparent;color:#f2f5ff;font:16px 'Pretendard',sans-serif;text-align:center}main{padding:16px;max-width:1032px;margin:auto}h2{color:#000;margin:0 0 5px;font-size:clamp(32px,4.7vw,48px);font-weight:800;line-height:1.25;overflow-wrap:anywhere;text-shadow:none}#donor{min-height:24px;font-size:16px;color:#000;text-shadow:none}#banner{position:relative;width:100%;aspect-ratio:5/1;margin:10px auto 4px}#prism-frame{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}#slot{--cell-height:min(84px,calc((100vw - 32px)*.084));position:absolute;left:17%;top:29%;width:66%;height:42%;overflow:hidden;font-size:clamp(18px,4.2vw,43px);color:#f2f5ff}#reel-track{transform:translateY(calc(-1*var(--cell-height)))}#reel{position:relative;will-change:transform}.cell{height:var(--cell-height);display:flex;align-items:center;justify-content:center;padding:0 8px;white-space:nowrap;overflow:hidden;font-weight:800;letter-spacing:-.8px;line-height:1.15}.cell span{min-width:0;max-width:100%;overflow:hidden;text-overflow:ellipsis}#selection{pointer-events:none;position:absolute;inset:0;z-index:2}#shade{pointer-events:none;position:absolute;inset:0;background:linear-gradient(#20213618,transparent 20%,transparent 80%,#20213618);z-index:1}#result{min-height:1.5em;font-size:clamp(18px,2.8vw,28px);font-weight:700;color:#000;overflow:hidden;white-space:nowrap;text-overflow:ellipsis;text-shadow:none}#list,#donor,#result{display:none}
</style>
<main><h2 id="title">룰렛 연결 중</h2><div id="donor"></div><div id="banner" data-design="prism-holo-18"><!-- PRISM_FRAME --><div id="slot" role="group" aria-label="슬롯 추첨창"><div id="reel-track"><div id="reel"></div></div><div id="shade"></div><div id="selection"></div></div></div><div id="list"></div><div id="result" hidden aria-hidden="true"></div></main>
<script>
const preview=new URLSearchParams(location.search).has('preview');
const token=location.hash.slice(1),headers={'X-Screen-Key':token};
const owner=Array.from(crypto.getRandomValues(new Uint8Array(16)),b=>b.toString(16).padStart(2,'0')).join(''),text=(id,value)=>document.getElementById(id).textContent=value;
let active=null,generation=0,animation=null,activeMode='idle';
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
function donationCaption(job){if(job.Donation.Platform==="manual")return job.Rule.Name;const d=job.Rule.Design||{},name=Array.from(job.Donation.Nickname||'익명'),limit=d.NicknameLimit||24;return name.slice(0,limit).join('')+(name.length>limit?'…':'')+'님이 '+Number(job.Donation.Amount).toLocaleString('ko-KR')+(job.Donation.Platform==='soop'?'개':'원')+' 후원 완료!';}
function cancelVisual(){generation++;if(animation){animation.cancel();animation=null;}}
function cell(name){const row=document.createElement('div'),label=document.createElement('span');row.className='cell';label.textContent=name;row.appendChild(label);return row;}
async function run(job){
 cancelVisual();const gen=generation;active=job.Attempt;activeMode='roulette';document.getElementById('banner').dataset.phase='roulette';
 const d=job.Rule.Design||{SpinSeconds:5,ResultSeconds:3,NicknameLimit:24,FontSize:32,Color:'#55ddcc',Background:'#131827',Font:'Pretendard'};
 const slot=document.getElementById('slot'),reel=document.getElementById('reel');
 // Concept 18 is fixed globally; timing, nickname limit and sound still use the saved job.
 text('title',donationCaption(job));text('donor','');
 text('list',job.Rule.Candidates.map(c=>c.Name).join(' · '));text('result','');
 const candidates=job.Rule.Candidates,winner=candidates.find(c=>c.Id===job.Winner);
 if(!winner)throw Error('결과 후보 없음');
 if(!preview){const started=await fetch('/screen/started',{method:'POST',headers:{...headers,'Content-Type':'application/json'},body:JSON.stringify({Owner:owner,Id:job.Id,Attempt:job.Attempt})});if(!started.ok)throw Error('연출 시작 신호 거부 — 운영자 확인 필요');if(gen!==generation)return;}
 const valid=job.Rule.Random?candidates.filter(c=>(job.EffectiveWeights||{})[c.Id]>0):[winner];
 text('list',valid.map(c=>c.Name).join(' · '));
 if(!valid.length)throw Error('유효 표시 후보 없음');
 reel.replaceChildren();reel.style.transform='translate3d(0,0,0)';delete reel.dataset.winner;
 {
  const steps=Math.max(30,Math.min(80,valid.length*6)),fragment=document.createDocumentFragment();
  for(let i=0;i<=steps;i++)fragment.appendChild(cell(valid[i%valid.length].Name));
  fragment.appendChild(cell(winner.Name));fragment.appendChild(cell(valid[(valid.findIndex(c=>c.Id===winner.Id)+1)%valid.length].Name));reel.appendChild(fragment);
  const height=reel.firstElementChild.getBoundingClientRect().height,target=-steps*height;
  const spin=reel.animate([{transform:'translate3d(0,0,0)'},{transform:'translate3d(0,'+target+'px,0)'}],{duration:d.SpinSeconds*1000,easing:'cubic-bezier(.12,.65,.08,1)',fill:'forwards'});animation=spin;
  try{await spin.finished;}catch(e){if(gen!==generation)return;throw e;}
  if(gen!==generation)return;reel.style.transform='translate3d(0,'+target+'px,0)';spin.cancel();animation=null;
 }
 reel.dataset.winner=winner.Id;
 if(gen!==generation)return;text('result',(job.Rule.Random?'당첨: ':'지정 실행: ')+winner.Name);
 await sleep(d.ResultSeconds*1000);if(gen!==generation)return;
 if(!preview){const response=await fetch('/screen/reveal',{method:'POST',headers:{...headers,'Content-Type':'application/json'},body:JSON.stringify({Owner:owner,Id:job.Id,Attempt:job.Attempt})});if(!response.ok)throw Error('완료 신호 거부 — 운영자 확인 필요');}
}
function showMusic(job,phase,stopped){
 const winner=job.Rule.Candidates.find(c=>c.Id===job.Winner);if(!winner)return;
 if(active!==job.Attempt||activeMode!=='music'){
  cancelVisual();active=job.Attempt;activeMode='music';const reel=document.getElementById('reel');reel.replaceChildren(cell(''),cell(winner.Name),cell(''));reel.style.transform='translate3d(0,0,0)';reel.dataset.winner=winner.Id;
  const limit=job.Rule.Design?.NicknameLimit||24,nickname=Array.from(job.Donation.Nickname||'익명');text('donor',nickname.slice(0,limit).join('')+(nickname.length>limit?'…':''));
 }
 document.getElementById('banner').dataset.phase=phase;text('title',donationCaption(job));text('donor','');text('result','');
}
async function tick(){try{
 const response=await fetch('/screen/state?owner='+encodeURIComponent(owner)+'&preview='+preview,{cache:'no-store',headers});if(!response.ok)throw Error(response.status===409?'다른 방송 화면 연결 중 — 중복 화면을 닫아 주세요':'화면 연결 오류 ('+response.status+') — 주소와 인증 확인 필요');const state=await response.json();
 if(state.Job&&['music','music-waiting','music-preparing','music-paused'].includes(state.Phase))showMusic(state.Job,state.Phase,state.Stopped);
 else if(state.Stopped||!state.Job){if(active!==null){cancelVisual();active=null;}activeMode='idle';document.getElementById('banner').dataset.phase='idle';text('title',state.Stopped?'실행 일시정지':'룰렛 대기');text('result','');}
 else if(state.Job.Attempt!==active||activeMode!=='roulette')run(state.Job).catch(e=>{text('result',e.message);if(!preview)fetch('/screen/error',{method:'POST',headers:{...headers,'Content-Type':'application/json'},body:JSON.stringify({Owner:owner,Id:state.Job.Id,Attempt:state.Job.Attempt})}).catch(()=>{});});
 }catch(e){cancelVisual();active=null;text('title',e.message||'연결 끊김 — 운영자 확인 필요');}finally{setTimeout(tick,700);}}
tick();
</script></html>
""".Replace("<!-- PRISM_FRAME -->",PrismFrame.Svg);
}
