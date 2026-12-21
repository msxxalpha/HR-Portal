(()=>{ 
const fmt=new Intl.DateTimeFormat("fa-IR-u-ca-persian",{year:"numeric",month:"numeric",day:"numeric",timeZone:"Asia/Tehran"});
const months=["فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند"],weeks=["ش","ی","د","س","چ","پ","ج"];
function norm(s){return(s||"").replace(/[۰-۹٠-٩]/g,d=>String("۰۱۲۳۴۵۶۷۸۹".indexOf(d)>=0?"۰۱۲۳۴۵۶۷۸۹".indexOf(d):"٠١٢٣٤٥٦٧٨٩".indexOf(d)))} function g2j(d){const p=fmt.formatToParts(d);return{y:+norm(p.find(x=>x.type==="year").value),m:+norm(p.find(x=>x.type==="month").value),day:+norm(p.find(x=>x.type==="day").value)}} 
function j2g(y,m,day){const guess=new Date(Date.UTC(y+621,m+1,day+19));for(let i=-45;i<=45;i++){const d=new Date(guess.getTime()+i*86400000),p=g2j(d);if(p.y===y&&p.m===m&&p.day===day)return d}throw new Error("invalid")}
function dim(y,m){return Math.round((j2g(m===12?y+1:y,m===12?1:m+1,1)-j2g(y,m,1))/86400000)} function first(y,m){return(j2g(y,m,1).getUTCDay()+1)%7}
function fa(n){return String(n).replace(/\d/g,d=>"۰۱۲۳۴۵۶۷۸۹"[+d])} function parse(v){const raw=norm(v).replaceAll("-","/").trim();const match=/^(\d{4})\/(\d{1,2})\/(\d{1,2})$/.exec(raw);if(!match)return null;const y=+match[1],m=+match[2],day=+match[3];if(y<1200||y>1600||m<1||m>12||day<1||day>31)return null;try{j2g(y,m,day);return{y,m,day}}catch{return null}}
function attach(input,trigger){let j=parse(input.value)||g2j(new Date()),wrap=input.parentElement,picker=document.createElement("div");picker.className="jalali-picker";wrap.appendChild(picker);
function render(){const total=dim(j.y,j.m),offset=first(j.y,j.m),today=g2j(new Date());picker.innerHTML='<div class="jp-head"><button type="button" data-prev>‹</button><div class="jp-title">'+months[j.m-1]+' '+fa(j.y)+'</div><button type="button" data-next>›</button></div><div class="jp-week">'+weeks.map(x=>'<div>'+x+'</div>').join("")+'</div><div class="jp-grid"></div>';const grid=picker.querySelector(".jp-grid");
for(let i=0;i<offset;i++){const e=document.createElement("button");e.type="button";e.className="jp-cell empty";grid.appendChild(e)}
for(let d=1;d<=total;d++){const b=document.createElement("button");b.type="button";b.className="jp-cell";b.textContent=fa(d);if(d===j.day)b.classList.add("selected");if(today.y===j.y&&today.m===j.m&&today.day===d)b.classList.add("today");b.onclick=(event)=>{event.preventDefault();event.stopPropagation();j={...j,day:d};input.value=j.y+"/"+String(j.m).padStart(2,"0")+"/"+String(j.day).padStart(2,"0");picker.classList.remove("open");input.dispatchEvent(new Event("change",{bubbles:true}))};grid.appendChild(b)}
picker.querySelector("[data-prev]").onclick=(event)=>{event.preventDefault();event.stopPropagation();j.m--;if(j.m<1){j.m=12;j.y--}j.day=Math.min(j.day,dim(j.y,j.m));render()};picker.querySelector("[data-next]").onclick=(event)=>{event.preventDefault();event.stopPropagation();j.m++;if(j.m>12){j.m=1;j.y++}j.day=Math.min(j.day,dim(j.y,j.m));render()}}
trigger.addEventListener("click",e=>{e.preventDefault();e.stopPropagation();const p=parse(input.value);if(p)j=p;render();document.querySelectorAll(".jalali-picker").forEach(x=>x!==picker&&x.classList.remove("open"));picker.classList.toggle("open")});input.addEventListener("focus",()=>{const p=parse(input.value);if(p)j=p;render();picker.classList.add("open")});document.addEventListener("click",e=>{if(!wrap.contains(e.target))picker.classList.remove("open")})}
// Pure calendar helpers are exposed for deterministic regression tests.
if(typeof window !== "undefined") window.HRPortalJalali = Object.freeze({g2j,j2g,parse,dim});
document.addEventListener("DOMContentLoaded",()=>{
document.querySelectorAll("input").forEach(input=>{
 if(input.type!=="text"||input.disabled||input.readOnly||input.closest(".jalali-picker"))return;
 const explicitlyJalali=input.hasAttribute("data-jalali-date");
 const label=input.closest("label");
 const clue=[input.name,input.id,input.placeholder,label?label.textContent:""].join(" ");
 if(!explicitlyJalali&&!/تاریخ|date|effective|startdate|enddate|fromdate|todate/i.test(clue))return;
 input.setAttribute("data-jalali-date","");
 let wrapper=input.parentElement;
 if(!wrapper.classList.contains("jalali-date-input")){
  wrapper=document.createElement("div");wrapper.className="jalali-date-input";
  input.parentNode.insertBefore(wrapper,input);wrapper.appendChild(input);
 }
 let trigger=wrapper.querySelector("[data-jalali-trigger]");
 if(!trigger){
  const existing=[...wrapper.querySelectorAll("button")].filter(b=>b.textContent.trim()==="تقویم");
  if(existing.length){
   trigger=existing[0];
   existing.slice(1).forEach(b=>b.remove());
   trigger.setAttribute("data-jalali-trigger","");
   trigger.setAttribute("aria-label","باز کردن تقویم شمسی");
  } else {
   trigger=document.createElement("button");trigger.type="button";trigger.className="btn btn-outline jalali-date-open";
   trigger.setAttribute("data-jalali-trigger","");trigger.textContent="تقویم";trigger.setAttribute("aria-label","باز کردن تقویم شمسی");
   wrapper.appendChild(trigger);
  }
 }
 const activeTrigger=wrapper.querySelector("[data-jalali-trigger]");
 if(activeTrigger){
  [...wrapper.querySelectorAll("button")].forEach(button=>{
   if(button!==activeTrigger&&button.textContent.trim()==="تقویم")button.remove();
  });
 }
});
document.querySelectorAll("[data-jalali-date]").forEach(input=>{
 const trigger=input.parentElement.querySelector("[data-jalali-trigger]");
 if(trigger)attach(input,trigger);
});
});
})();