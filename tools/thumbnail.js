const fs=require('fs'),ui='D:/Claude work/RoadLaneLock/ui/';
const svg=n=>fs.readFileSync(ui+n+'.svg','utf8');
const mods=[['Recorder','交通信息','Traffic info'],['LaneChange','车道规则','Lane rules'],['Junction','路口规则','Junction rules'],['Detour','拥堵疏导','Congestion relief'],['Parking','路边停车','Parking'],['Transit','公共交通','Public transport']];
const html=`<!DOCTYPE html><html><head><meta charset="utf-8"><style>
*{margin:0;box-sizing:border-box}
body{width:1280px;height:720px;overflow:hidden;font-family:"Microsoft YaHei UI","Segoe UI",sans-serif;color:#f1f4f5;
background:radial-gradient(ellipse 900px 520px at 50% 28%,#2a4058 0%,#18222f 55%,#0f151d 100%);display:flex;flex-direction:column;align-items:center}
.hero{margin-top:74px;width:250px;height:250px;border-radius:58px;background:linear-gradient(150deg,#36536e,#1d2a39);
box-shadow:0 24px 60px rgba(0,0,0,.5),inset 0 1px 0 rgba(255,255,255,.14);display:flex;align-items:center;justify-content:center}
.hero svg{width:190px;height:190px}
h1{margin-top:28px;font-size:46px;font-weight:700;letter-spacing:.5px}
h1 span{color:#22d3ee;font-weight:600;margin-left:18px}
.row{margin-top:44px;display:flex;gap:26px}
.m{width:170px;display:flex;flex-direction:column;align-items:center}
.ic{width:88px;height:88px;border-radius:24px;background:rgba(255,255,255,.07);border:1px solid rgba(255,255,255,.12);
display:flex;align-items:center;justify-content:center}
.ic svg{width:54px;height:54px}
.zh{margin-top:12px;font-size:23px;font-weight:600}
.en{margin-top:2px;font-size:16px;color:#adbbc1}
</style></head><body>
<div class="hero">${svg('RoadLaneLock')}</div>
<h1>Traffic Toolbox<span>交通工具箱</span></h1>
<div class="row">${mods.map(([f,z,e])=>`<div class="m"><div class="ic">${svg(f)}</div><div class="zh">${z}</div><div class="en">${e}</div></div>`).join('')}</div>
</body></html>`;
fs.writeFileSync(process.argv[2],html);
