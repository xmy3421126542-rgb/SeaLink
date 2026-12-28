"""Build the local WPF setup application on Windows. No game access and no network."""
from pathlib import Path
import argparse, os, hashlib, json, zipfile, struct, zlib, re, subprocess, sys

HERE = Path(__file__).resolve().parent
TOOLS_VERSION = '1.3.0-beta'
SCRIPTS = ('config.cjs', 'detect.cjs', 'main.cjs', 'mcp.cjs', 'batch.cjs', 'structure.cjs')
EXAMPLES = ('local-tool.cjs', 'deepseek-tools.json')
NODE_SHA = '3602f2bb1a10f2cbab4c36886218a33c1ab3db87290e73b033c46c77147d0237'
NODE_LICENSE_SHA = '148eacf7863ef4329224a29398623077200a27194aa075569faf4a0a85566ca5'
def sha(data):
    return hashlib.sha256(data).hexdigest()

def icon(target):
    def chunk(k,d): return struct.pack('>I',len(d))+k+d+struct.pack('>I',zlib.crc32(k+d))
    def color(x,y):
        if max(0,abs(x-32)-19)**2+max(0,abs(y-32)-19)**2>12**2:return (0,0,0,0)
        bg=(12,43,55,255)
        for i in range(3):
            q=abs(x-32)
            yy=y-10-11*i
            if q<21:
                if .48*q<=yy<=20-.48*q:return [(146,251,213,255),(58,213,182,255),(35,170,162,255)][i]
                if 20-.48*q<yy<=27-.48*q:return (28,189-i*26,157-i*13,255) if x<32 else (14,144-i*15,143-i*13,255)
        return bg
    parts=[]
    for n in (16,24,32,48,64,128):
        raw=b''
        for y in range(n):
            raw+=b'\0'
            for x in range(n):
                colors=[color((x+u/4)*64/n,(y+v/4)*64/n) for u in range(4) for v in range(4)]
                raw+=bytes(sum(c[j] for c in colors)//16 for j in range(4))
        parts.append((n,b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b'')))
    head=struct.pack('<HHH',0,1,len(parts))
    payload=b''
    for n,part in parts:
        head+=struct.pack('<BBBBHHII',n,n,0,0,1,32,len(part),6+len(parts)*16+len(payload))
        payload+=part
    target.write_bytes(head+payload)

def tool_payload():
    # Read only the release entry points. Never package a game directory or its user data.
    sources = [(name, HERE.parent/'SeaLink'/name) for name in SCRIPTS]
    sources += [('examples/'+name, HERE.parent/'examples'/name) for name in EXAMPLES]
    files = {}
    for name, path in sources:
        if path.resolve(strict=True) != path or not path.is_file() or not 0 < path.stat().st_size <= 1048576:
            raise ValueError('Invalid tool source: '+name)
        data = path.read_bytes()
        if name == 'examples/local-tool.cjs':
            # The installer puts examples inside SeaLink/. Only adjust the adapter's imports.
            data = data.replace(b"require('../SeaLink/", b"require('../")
        files[name] = data
    if ('SeaLink Tools '+TOOLS_VERSION).encode() not in files['main.cjs']:
        raise ValueError('Expected SeaLink Tools '+TOOLS_VERSION)
    return files

def make_bundle(base,patch,node,dest):
    hashes={}; builds=[]
    tools=tool_payload()
    def add(name,data):
        if name in hashes: raise ValueError(name)
        hashes[name]=sha(data)
        out.writestr(name,data)
    with zipfile.ZipFile(dest,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as out:
        for version,release in [('1.2.1',patch),('1.2.0',base)]:
            rows=json.loads((release/'versions.json').read_text('utf-8'))
            if len(rows)!=47 or len(set((r['mc'],r['loader']) for r in rows))!=47: raise ValueError(version)
            for row in rows:
                name=row['file']
                if not re.fullmatch(r'mods/(?:Fabric|Forge|NeoForge)/sealink-[a-z0-9.-]+\.jar',name):raise ValueError(name)
                data=(release/name).read_bytes()
                if sha(data)!=row['sha256'] or not name.endswith('-'+version+'.jar'): raise ValueError(name)
                add(name,data)
                builds.append(dict(Mc=row['mc'],Loader=row['loader'],Need=row['requires'],File=name,Version=version))
            for file, data in tools.items():
                add(version+'/'+file,data)
            readme=(HERE/'installed.txt').read_text('utf-8').replace('%%VERSION%%',version).replace('%%TOOLS%%',TOOLS_VERSION)
            add(version+'/README.txt',readme.encode('utf-8-sig'))
        for name,expected in [('node.exe',NODE_SHA),('LICENSE.txt',NODE_LICENSE_SHA)]:
            data=(node/name).read_bytes()
            if sha(data)!=expected: raise ValueError('Node 24.19.0 x64 checksum mismatch for '+name)
            add('runtime/'+name,data)
        out.writestr('manifest.json',json.dumps({'Builds':builds,'Hashes':hashes,'ToolsVersion':TOOLS_VERSION},ensure_ascii=False).encode())

def compile_app(build,output,test=False):
    fx=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    args=[fx/'csc.exe','/nologo','/optimize+','/target:'+('exe' if test else 'winexe'),'/platform:x64',
          '/codepage:65001','/out:'+str(output),'/win32icon:'+str(build/'setup.ico'),'/win32manifest:'+str(HERE/'app.manifest'),
          '/resource:'+str(build/'bundle.zip')+',Bundle','/resource:'+str(HERE/'Window.xaml')+',Window',
          '/main:SeaLinkSetup.'+('Smoke' if test else 'Program')]
    for ref in ['System','System.Core','System.IO.Compression','System.IO.Compression.FileSystem','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Xaml','System.Xml','WPF/WindowsBase','WPF/PresentationCore','WPF/PresentationFramework']:
        args+=['/r:'+str(fx/(ref+'.dll'))]
    args+=[HERE/(s+'.cs') for s in ['Discovery','Installer','Catalog','PackReader','Program','PackView','Targets']+(['Smoke'] if test else [])]
    subprocess.run(args,check=True)

if __name__=='__main__':
    a=argparse.ArgumentParser()
    for name in ['release','patch','node','build','out']:a.add_argument(name,type=Path)
    a.add_argument('--test',action='store_true')
    a.add_argument('--reuse',action='store_true',help='Reuse trusted local bundle for UI iteration')
    p=a.parse_args()
    p.build.mkdir(parents=True,exist_ok=True);p.out.parent.mkdir(parents=True,exist_ok=True)
    if not p.reuse:
        make_bundle(p.release,p.patch,p.node,p.build/'bundle.zip')
    else:
        with zipfile.ZipFile(p.build/'bundle.zip') as bundle:
            if json.loads(bundle.read('manifest.json')).get('ToolsVersion')!=TOOLS_VERSION:
                raise ValueError('Stale tools bundle. Run again without --reuse.')
            for name, data in tool_payload().items():
                if any(bundle.read(v+'/'+name)!=data for v in ('1.2.0','1.2.1')):
                    raise ValueError('Updated tool sources. Run again without --reuse.')
    icon(p.build/'setup.ico')
    compile_app(p.build.resolve(),p.out.resolve(),p.test)
    print(p.out,p.out.stat().st_size,sha(p.out.read_bytes()))

