const fs=require('fs'),path=require('path');
const source=fs.readFileSync(path.join(__dirname,'../src/YtmThemes.cs'),'utf8');
const themes=source.split('\n').filter(l=>l.includes('new YtmThemePreset { Id=')).map(line=>Object.fromEntries([...line.matchAll(/(\w+)=("[^"]*"|true|false|\d+\.\d+)/g)].map(m=>[m[1],JSON.parse(m[2])])));
if(!themes.length||themes.some(t=>!t.Name||!t.AccentHex))throw Error('Check Windows theme definitions');
console.log(themes.length,'presets');
const service=fs.readFileSync(path.join(__dirname,'../src/BetterLyricsService.cs'),'utf8');
const presets=Object.fromEntries([...service.matchAll(/new YtmEqPreset \{ Name = "([^"]+)", Gains = new double\[\] \{ ([^}]+) \}/g)].map(m=>[m[1],m[2].split(',').map(Number)]));
if(Object.keys(presets).length!==10)throw Error('Windows equalizer presets changed');
fs.writeFileSync(path.join(__dirname,'app/src/main/assets/themes.js'),'const themes='+JSON.stringify(themes,null,1)+';\nconst presets='+JSON.stringify(presets)+';\n');
