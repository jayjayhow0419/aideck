namespace AiDeck
{
    /// <summary>Scripts that run inside web tiles. They talk to the app with a per-tile token.</summary>
    static class PageScript
    {
        // __T__ token, __H__ {host:[selectors]}
        public const string Boot = @"(()=>{ if(window.top!==window||window.__aideck)return;
const T='__T__', post=(o)=>window.chrome.webview.postMessage(Object.assign({k:T},o));
const sheet=new CSSStyleSheet(); let hides=__H__;
const host=()=>location.hostname.toLowerCase();
const paint=()=>{ let css='*{scrollbar-width:thin}'; for(const s of (hides[host()]||[])) css+='\n'+s+'{display:none!important}';
  sheet.replaceSync('*{scrollbar-width:thin}'); try{sheet.replaceSync(css)}catch(e){}
  if(!document.adoptedStyleSheets.includes(sheet)) document.adoptedStyleSheets=[...document.adoptedStyleSheets,sheet]; };
paint(); addEventListener('load',paint);
// 从别的浏览器拖网址进来：交给软件新建窗口，而不是让当前网页跳走
let inner=false; addEventListener('dragstart',()=>inner=true,true); addEventListener('dragend',()=>inner=false,true);
const outside=(e)=>!inner&&e.dataTransfer&&[...e.dataTransfer.types].includes('text/uri-list')&&![...e.dataTransfer.types].includes('Files')&&!(e.target.closest&&e.target.closest('input,textarea,[contenteditable]'));
addEventListener('dragover',(e)=>{ if(outside(e)){e.preventDefault();e.stopImmediatePropagation();e.dataTransfer.dropEffect='copy';} },true);
addEventListener('drop',(e)=>{ if(e.isTrusted&&outside(e)){e.preventDefault();e.stopImmediatePropagation();post({t:'drop',url:e.dataTransfer.getData('text/uri-list').split('\n')[0]});} },true);
// Muse 在宽窗口里自动弹出的右边栏：点它自己的关闭按钮；人自己点开的不关
if(/(^|\.)muse\.ai$/.test(host())){ let mine=false; addEventListener('pointerdown',(e)=>{ if(e.isTrusted&&e.target.closest) mine=!e.target.closest('[data-testid=hatch-status-panel-close]')&&(mine||!!e.target.closest('[data-testid^=hatch-status-panel-open]')); },true);
  setInterval(()=>{ if(mine||document.hidden||innerWidth<1000)return; const b=document.querySelector('[data-testid=hatch-status-panel-close]'); if(b) b.click(); },600); }
let stop=null;
const esc=(s)=>CSS.escape(s);
const one=(s,el)=>{ try{const l=document.querySelectorAll(s);return l.length===1&&l[0]===el}catch(e){return false} };
const selector=(el)=>{
  if(el.id&&!/\d{3,}|^radix|^:/.test(el.id)&&one('#'+esc(el.id),el)) return '#'+esc(el.id);
  for(const a of ['data-testid','aria-label','role']){ const v=el.getAttribute(a); if(v){const s=el.tagName.toLowerCase()+'['+a+'='+JSON.stringify(v)+']'; if(one(s,el)) return s;} }
  let parts=[],n=el; while(n&&n!==document.documentElement){ const p=n.parentElement; let s=n.tagName.toLowerCase();
    if(p){const same=[...p.children].filter(c=>c.tagName===n.tagName); if(same.length>1) s+=':nth-of-type('+(same.indexOf(n)+1)+')';}
    parts.unshift(s); if(n===document.body)break; n=p; } return parts.join('>'); };
const pick=()=>{ if(stop) stop();
  const box=document.createElement('div'), tip=document.createElement('div'); let cur=null;
  Object.assign(box.style,{position:'fixed',zIndex:2147483646,pointerEvents:'none',border:'2px solid #7C8CFF',background:'rgba(124,140,255,.22)',borderRadius:'6px',display:'none'});
  Object.assign(tip.style,{position:'fixed',zIndex:2147483647,pointerEvents:'none',left:'50%',bottom:'14px',transform:'translateX(-50%)',background:'#15161A',color:'#fff',font:'13px sans-serif',padding:'8px 14px',borderRadius:'16px',maxWidth:'90vw',textAlign:'center'});
  const base='点一下要隐藏的部分 · ↑ 选大一点 · Esc 结束'; tip.textContent=base; document.documentElement.append(box,tip);
  const show=()=>{ if(!cur)return; const r=cur.getBoundingClientRect(); Object.assign(box.style,{display:'block',left:r.left+'px',top:r.top+'px',width:r.width+'px',height:r.height+'px'}); };
  const needed=(el)=>{ const r=el.getBoundingClientRect(); return el===document.body||el===document.documentElement||el.matches('textarea,[contenteditable]')||!!el.querySelector('textarea,[contenteditable]')||r.width*r.height>innerWidth*innerHeight*.7; };
  const move=(e)=>{ cur=e.target; tip.textContent=base; show(); };
  const eat=(e)=>{ e.preventDefault(); e.stopImmediatePropagation(); };
  const click=(e)=>{ eat(e); if(!cur)return; if(needed(cur)){ tip.textContent='这里有聊天框或主要内容，不能隐藏'; return; } post({t:'hide',host:host(),sel:selector(cur)}); box.style.display='none'; cur=null; };
  const key=(e)=>{ if(e.key==='Escape'){eat(e);stop();} else if(e.key==='ArrowUp'&&cur&&cur.parentElement){eat(e);cur=cur.parentElement;show();} };
  const evs=[['mousemove',move],['click',click],['mousedown',eat],['mouseup',eat],['pointerdown',eat],['pointerup',eat],['keydown',key]];
  evs.forEach(([n,f])=>addEventListener(n,f,true));
  stop=()=>{ evs.forEach(([n,f])=>removeEventListener(n,f,true)); box.remove(); tip.remove(); stop=null; }; };
// 学路线：记下人依次点了哪些按钮，以后在后台照着点一遍就能到额度页
let rec=null;
const target=(e)=>e.target.closest('button,a,[role=button],[role=menuitem],[role=tab],[role=link],li,label')||e.target;
const learn=(on)=>{ if(rec){removeEventListener('click',rec,true);rec=null;} if(on){ rec=(e)=>{ if(!e.isTrusted)return; const el=target(e); if(el.matches('input,textarea,[contenteditable]'))return; post({t:'step',sel:selector(el),text:(el.innerText||el.getAttribute('aria-label')||'').trim().slice(0,40)}); }; addEventListener('click',rec,true); } };
Object.defineProperty(window,'__aideck',{value:Object.freeze({learn,hides:(h)=>{hides=h;paint();},pick,usage:(f)=>f().then((d)=>post({t:'usage',d}))})});
})();";

        // Repeats one learned click. __S__ selector, __X__ text on the button.
        public const string Step = @"(()=>{ const s=__S__, x=__X__, seen=(e)=>e&&e.getClientRects().length>0; let el=null;
const same=(e)=>!x||((e.innerText||e.getAttribute('aria-label')||'').trim().slice(0,40)===x);
try{ const l=[...document.querySelectorAll(s)].filter(seen); el=l.find(same)||null; }catch(e){}
if(!el&&x) el=[...document.querySelectorAll('button,a,[role=button],[role=menuitem],[role=tab],[role=link],li,label,div,span')].filter(e=>seen(e)&&same(e)).pop()||null;
if(!el){ try{ const l=[...document.querySelectorAll(s)].filter(seen); if(l.length===1) el=l[0]; }catch(e){} }
if(!el) return false; const o={bubbles:true,cancelable:true,view:window}; for(const n of ['pointerdown','mousedown','pointerup','mouseup']) el.dispatchEvent(new (n[0]==='p'?PointerEvent:MouseEvent)(n,o)); el.click(); return true; })()";

        // Reads the signed-in account's own allowance from muse.ai, the same data its Settings > Usage page shows.
        /// <summary>Lets a picture be dragged from one web tile into another as a file.</summary>
        public const string Drag = @"(()=>{ if(window.top!==window||window.__aidrag)return;
const T='__T__', post=(o)=>window.chrome.webview.postMessage(Object.assign({k:T},o)); let mine=false;
const pic=(e)=>{ const p=(e.composedPath&&e.composedPath()[0])||e.target; if(!p||p.nodeType!==1)return null; if(p.tagName==='IMG')return p; const l=p.querySelectorAll('img'); return l.length===1&&!(p.textContent||'').trim()?l[0]:null; };
addEventListener('dragstart',(e)=>{ if(!e.isTrusted)return; const i=pic(e); if(!i)return; const src=i.currentSrc||i.src; if(!src)return; mine=true; post({t:'img',src}); },true);
addEventListener('dragend',()=>{ if(mine){mine=false;post({t:'imgend'});} },true);
const api=window.__aidrag={ on:false,
  // 图片从别的格子拖过来：把它变成文件，交给网页自己的“拖文件进来”
  give:(b64,name,type,x,y)=>{ const s=atob(b64),a=new Uint8Array(s.length); for(let i=0;i<s.length;i++)a[i]=s.charCodeAt(i); const f=new File([a],name,{type}); const fresh=()=>{const d=new DataTransfer();d.items.add(f);return d;}; const dt=fresh();
    const el=document.elementFromPoint(x,y)||document.body; const ev=(n)=>{ const v=new DragEvent(n,{bubbles:true,cancelable:true,composed:true,dataTransfer:dt,clientX:x,clientY:y}); el.dispatchEvent(v); return v.defaultPrevented; };
    ev('dragenter'); if(ev('dragover')){ ev('drop'); return 'drop'; } ev('dragleave');
    const box=el.closest('textarea,[contenteditable=true]')||document.querySelector('[contenteditable=true],textarea'); if(box){ const v=new ClipboardEvent('paste',{bubbles:true,cancelable:true,composed:true,clipboardData:fresh()}); box.dispatchEvent(v); if(v.defaultPrevented)return 'paste'; }
    const ins=[...document.querySelectorAll('input[type=file]')].filter(i=>!i.disabled&&(!i.accept||/image|\*\/|\.(png|jpe?g|webp|gif)/i.test(i.accept))); if(ins.length){ const i=ins[ins.length-1]; i.files=fresh().files; i.dispatchEvent(new Event('input',{bubbles:true})); i.dispatchEvent(new Event('change',{bubbles:true})); return 'input'; }
    return ''; },
  grab:(u)=>{ fetch(u).then(r=>r.ok?r.blob():Promise.reject()).then(b=>new Promise((k,j)=>{const r=new FileReader();r.onload=()=>k(r.result);r.onerror=j;r.readAsDataURL(b);})).then(d=>post({t:'grab',d})).catch(()=>post({t:'grab',d:''})); } };
const take=(e)=>api.on&&!mine&&e.isTrusted&&e.dataTransfer, eat=(e)=>{e.preventDefault();e.stopImmediatePropagation();};
for(const n of ['dragenter','dragover','dragleave']) addEventListener(n,(e)=>{ if(take(e)){ eat(e); if(n!=='dragleave') e.dataTransfer.dropEffect='copy'; } },true);
addEventListener('drop',(e)=>{ if(take(e)){ eat(e); api.on=false; post({t:'dropimg',x:e.clientX,y:e.clientY}); } },true);
})();";

        /// <summary>Notices new messages in a page nobody is looking at, and tells when a page can be loaded again without harm.</summary>
        public const string Watch = @"(()=>{ if(window.top!==window||window.__aiwatch)return;
const T='__T__', post=(t)=>window.chrome.webview.postMessage({k:T,t}), born=Date.now(), seen=new Set();
let input=0, changed=0, first=0, told=0, timer=0, ready=false, path=location.pathname;
const OUT='nav,aside,header,footer,script,style,noscript,textarea,input,select,button,time,[contenteditable=true],[role=navigation],[role=banner],[role=complementary],[role=tooltip],[role=menu],[role=status],[role=progressbar],[role=textbox],[aria-hidden=true]';
const WAIT=/^(is )?(thinking|typing|working|searching|loading|reading|waking|connecting|online|offline)|^(正在|思考|搜索中|加载)/i;
const norm=(s)=>s.replace(/\d+/g,'#').replace(/\s+/g,' ').trim();
const weigh=(s)=>s.length+2*(s.match(/[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]/g)||[]).length;
// 只在网页里比对哪些字是新出现的，不保存也不传出内容
const scan=()=>{ let fresh=0,n=0; if(!document.body)return 0; if(seen.size>60000) seen.clear();
  const w=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT|NodeFilter.SHOW_ELEMENT,(x)=>x.nodeType===3?NodeFilter.FILTER_ACCEPT:x.matches(OUT)?NodeFilter.FILTER_REJECT:NodeFilter.FILTER_SKIP);
  while(w.nextNode()&&++n<20000){ const t=norm(w.currentNode.data); if(t.length<2||seen.has(t))continue; seen.add(t); if(!WAIT.test(t)) fresh+=weigh(t); } return fresh; };
const looking=()=>document.hasFocus()&&Date.now()-input<60000;
const check=()=>{ timer=0; first=0; const now=Date.now();
  if(!ready){ if(now-born<12000){ timer=setTimeout(check,12500-(now-born)); return; } ready=true; scan(); return; }
  const moved=path!==location.pathname; path=location.pathname; const fresh=scan(); if(fresh>=5&&!moved&&!looking()) post('new'); };
const start=()=>{ new MutationObserver(()=>{ const now=changed=Date.now(); first=first||now; if(timer&&now-first>20000)return; clearTimeout(timer); timer=setTimeout(check,2500); }).observe(document.documentElement,{childList:true,characterData:true,subtree:true}); timer=setTimeout(check,12500); };
document.documentElement?start():addEventListener('DOMContentLoaded',start);
for(const n of ['pointermove','pointerdown','keydown','wheel','focus']) addEventListener(n,(e)=>{ if(!e.isTrusted)return; const now=Date.now(); if(n!=='focus') input=now; if(now-told>1500){ told=now; post('seen'); } },{capture:true,passive:true});
const draft=()=>[...document.querySelectorAll('textarea,input:not([type]),input[type=text],input[type=search],[contenteditable=true]')].some(e=>(e.value||(e.isContentEditable&&e.textContent)||'').trim()!=='');
window.__aiwatch={
  // 可以放心重新加载：一分钟没人动、没有打了一半的字、没有正在出来的回复
  free:()=>Date.now()-input>60000&&Date.now()-changed>8000&&!draft(),
  // 像切回这个标签页那样叫它一声，网页会自己去取新消息；不重新加载
  nudge:()=>{ if(looking())return; const was=document.visibilityState; if(was!=='visible'){ Object.defineProperty(document,'visibilityState',{configurable:true,get:()=>'visible'}); Object.defineProperty(document,'hidden',{configurable:true,get:()=>false}); }
    try{ document.dispatchEvent(new Event('visibilitychange',{bubbles:true})); window.dispatchEvent(new Event('focus')); window.dispatchEvent(new Event('online')); }catch(e){}
    if(was!=='visible') setTimeout(()=>{ delete document.visibilityState; delete document.hidden; },1500); } };
})();";

        // Approach from CodexBar and ai-usage-dashboard (both MIT, see THIRD-PARTY-NOTICES.txt). Unofficial: may break when muse.ai changes.
        public const string MuseUsage = @"window.__aideck&&window.__aideck.usage(async()=>{
const RE=/""([0-9a-f]{40,})"",[^""]{0,200}""fetchSubscriptionAction""/;
const text=(p)=>fetch(p,{credentials:'omit'}).then(r=>r.ok?r.text():'').catch(()=>'');
const chunks=(t)=>[...new Set(String(t).match(/\/_next\/static\/(?:immutable\/)?chunks\/[\w~.\-\/]+?\.js/g)||[])];
const scan=async(ps,max)=>{ ps=ps.slice(0,max); for(let i=0;i<ps.length;i+=8) for(const b of await Promise.all(ps.slice(i,i+8).map(text))){const m=RE.exec(b); if(m)return m[1];} return ''; };
const find=async()=>{
  const seen=[...performance.getEntriesByType('resource').map(e=>e.name),...[...document.scripts].map(s=>s.src)].filter(u=>/\/_next\/static\/.*\.js(\?|$)/.test(u));
  let id=await scan([...new Set(seen)].reverse(),600); if(id) return id;
  const page=await fetch('/',{headers:{Accept:'text/html'}}); if(!page.ok) return '';
  const ps=chunks(await page.text()).slice(0,96); let all='';
  for(let i=0;i<ps.length;i+=8){ all+='\n'+(await Promise.all(ps.slice(i,i+8).map(text))).join('\n');
    const mod=/\.A\((\d+)\)\.then\(\(\{[^}]*Settings/.exec(all);
    const l=mod&&new RegExp('[,{\\[]'+mod[1]+',\\w+=>\\{\\w+\\.v\\(\\w+=>Promise\\.all\\(\\[([^\\]]*)').exec(all);
    if(l) return scan(chunks(l[1].replace(/""static\//g,'""/_next/static/')),32); }
  return ''; };
const ask=async(id)=>{
  const r=await fetch('/',{method:'POST',headers:{Accept:'text/x-component','Next-Action':id,'Content-Type':'text/plain;charset=UTF-8'},body:JSON.stringify([{includeAgreement:true}])});
  if(!r.ok) return null;
  for(const line of (await r.text()).split('\n')){ const m=/^[0-9a-f]+:(\{.*\})\s*$/.exec(line); if(!m)continue; try{const o=JSON.parse(m[1]); if(o&&o.success===true&&o.subscription) return o.subscription;}catch(e){} }
  return null; };
try{
  let id='__ID__', sub=id?await ask(id):null;
  if(!sub){ id=await find(); if(!id) return {error:'id'}; sub=await ask(id); if(!sub) return {error:'reply'}; }
  const u=sub.usage||{};
  return {id,pct:typeof u.percentUsed==='number'?u.percentUsed:-1,resets:Number(u.resetsAt)||0,label:String(sub.usageRowValueLabel||''),plan:String((sub.tier&&sub.tier.name)||''),
    extra:Number(sub.topupTotal)>0?String(sub.topupRowValueLabel||''):''};
}catch(e){ return {error:'net '+String(e&&e.message||e).slice(0,80)}; }
});";
    }
}
