// A one-shot check of the three animation inputs, never included on /stage.
const $=id=>document.getElementById(id);
export function deskPanel(send){
 const start=$('checkDesk'),close=$('hideCheck'),section=$('deskResult');
 const chips=[['kbdSeen','键盘'],['moveSeen','鼠标移动'],['clickSeen','鼠标按键']];
 start.onclick=()=>send('desk-check');
 close.onclick=()=>send('desk-end');
 function update(s,connected){
  const enabled=connected&&s.m===1&&s.sheet<0&&s.d===0;
  const phase=s.check||0,done=phase>=3;
  start.hidden=!enabled||phase===1||phase===2;
  start.textContent=done?'重新检测':'检测键鼠';
  section.hidden=!enabled||!phase;
  if(section.hidden)return;
  close.textContent=done?'收起':'取消检测';
  $('checkList').hidden=phase!==3;
  const hit=s.received||0;
  let title='',note='';
  if(phase===1){
    title='按 Alt + Tab 切到游戏';
    note='请在 30 秒内切换。进入游戏后等一秒，按 W、移动鼠标，再点一下鼠标。切回这里看结果。';
  }else if(phase===2){
    title='正在检测游戏窗口中的操作';
    note='按 W、移动鼠标并点击。切回控制台或经过 20 秒后结束，只显示三项是否收到。';
  }else if(phase===3){
    title=hit===7?'三项操作都收到了':'键鼠检测结果';
    chips.forEach(([id,name],i)=>{
      const ok=Boolean(hit&(1<<i));
      const el=$(id);
      el.textContent=name+(ok?' · 已收到':' · 未收到');el.dataset.ok=ok?'1':'0';
    });
    note=hit===7?'如果 OBS 里的手仍不动，请刷新对应的浏览器源，检查是否使用了本页提供的地址。':
         s.registered!==3&&!s.test?'部分设备未能启用 Windows 后台输入。请暂停联动，再重新选择键鼠并开始联动。':
         hit===0?'切换到游戏后没有收到这三类操作。请在游戏窗口内按 W、移动并点击鼠标，保持两秒再切回。也可以先在普通窗口做一次对照。':
         hit===5?'已收到按键，但没有移动信号。可在游戏的无边框窗口模式下再测一次。':
         '可以切到普通窗口，用同样的操作再测一次。只有游戏里缺少信号时，请检查游戏窗口模式与应用权限。';
  }else{
    title='本次没有检测到窗口切换';
    note='请将控制台和游戏分别打开。点击「重新检测」，再按 Alt + Tab 切换到游戏。';
  }
  $('checkTitle').textContent=title;$('checkNote').textContent=note;
 }
 return {update};
}
