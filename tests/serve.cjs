const http=require('node:http'),fs=require('node:fs'),path=require('node:path');
const root=path.join(__dirname,'../public');
const types={'.html':'text/html','.js':'text/javascript','.css':'text/css','.woff2':'font/woff2','.webmanifest':'application/manifest+json','.png':'image/png','.txt':'text/plain'};
const server=http.createServer((req,res)=>{
  let name=req.url.split('?')[0].slice(1)||'index.html';
  if(name==='JARVIS-1.4.2.apk'||name==='JARVIS-Lite-1.4.2.apk'){
    const file=path.join(__dirname,'../releases',name);
    if(!fs.existsSync(file)){res.writeHead(404);res.end();return}
    res.writeHead(200,{'Content-Type':'application/vnd.android.package-archive','Content-Disposition':'attachment; filename="'+name+'"','Content-Length':fs.statSync(file).size});
    fs.createReadStream(file).pipe(res);return
  }
  if(!/^[a-zA-Z\d.-]+$/.test(name)||!types[path.extname(name)]||!fs.existsSync(path.join(root,name))){res.writeHead(404);res.end();return}
  res.setHeader('Content-Type',types[path.extname(name)]);
  if(name==='index.html')res.setHeader('Content-Security-Policy',fs.readFileSync(path.join(root,'_headers'),'utf8').match(/Content-Security-Policy: (.*)/)[1]);
  fs.createReadStream(path.join(root,name)).pipe(res);
});
server.listen(48817,'127.0.0.1',()=>console.log('http://127.0.0.1:48817/'));
