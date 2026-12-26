"""Read only the nominated workflow output. Do not launch anything from it."""
from pathlib import Path
import hashlib, json, os, re, shutil, stat, urllib.request, zipfile, collections
project='smccolm/MR_Electronics_Simulator'
build=51934865254
artifact=17907037756
revision='d1e95ee75c9267b17dada4ceb60c01229d3956e0'
expected='6e72429bfa003ebaf6eedcceca83214d394188bdfeef25536f70c5f775554388'
class GitHubRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,req,fp,code,msg,headers,newurl):
        if not newurl.startswith('https://'):
            raise ValueError('Expected a secure redirect')
        return urllib.request.Request(newurl,headers={'User-Agent':'MRLab-install-check'})
opener=urllib.request.build_opener(GitHubRedirect())
def request(endpoint):
    base='https://api.github.com/repos/'+project+'/actions/'
    req=urllib.request.Request(base+endpoint)
    req.add_unredirected_header('Authorization','Bearer '+os.environ['GH_TOKEN'])
    return opener.open(req,timeout=120)
with request('runs/'+str(build)) as response:
    run=json.load(response)
assert run['conclusion']=='success' and run['head_sha']==revision and run['head_branch']=='main'
with request('artifacts/'+str(artifact)) as response:
    meta=json.load(response)
assert meta['workflow_run']['id']==build and not meta['expired'] and meta['name']=='MRLab-windows-x64'
assert meta['digest']=='sha256:'+expected
archive=Path('audit.zip')
with request('artifacts/'+str(artifact)+'/zip') as response, archive.open('xb') as dst:
    shutil.copyfileobj(response,dst)
def digest(path):
    h=hashlib.sha256()
    with path.open('rb') as src:
        for chunk in iter(lambda:src.read(1048576),b''):h.update(chunk)
    return h.hexdigest()
assert digest(archive)==expected and archive.stat().st_size==meta['size_in_bytes']
print('SEC_ZIP_OK',archive.stat().st_size,expected)
out=Path('bundle')
out.mkdir()
with zipfile.ZipFile(archive) as z:
    seen=set()
    size=0
    assert len(z.infolist())<10000
    for info in z.infolist():
        name=info.filename.rstrip('/')
        assert name and re.fullmatch(r'[-A-Za-z0-9_+. /()@,]+',name),repr(name)
        for part in name.split('/'):
            assert part not in ('','.','..') and part[-1] not in ' .'
            assert not re.fullmatch(r'(?i)(CON|PRN|AUX|NUL|COM\d|LPT\d)',part.split('.')[0])
        assert not stat.S_ISLNK(info.external_attr>>16) and not info.flag_bits&1
        assert name.casefold() not in seen
        seen.add(name.casefold())
        size+=info.file_size
        assert size<=2000000000
    assert z.testzip() is None
    z.extractall(out)
assert (out/'REVISION.txt').read_text().strip()==revision
files=[p for p in out.rglob('*') if p.is_file()]
ext=collections.Counter(p.suffix.lower() for p in files)
print('SEC_LAYOUT_OK',len(files),size,json.dumps(ext,sort_keys=True))
pe=[]
for p in files:
    rel=p.relative_to(out).as_posix()
    with p.open('rb') as f: magic=f.read(2)
    if magic==b'MZ':
        assert p.suffix.lower() in ('.dll','.exe'),rel
        pe.append(rel)
    if p.suffix.lower()=='.exe' or p.name in ('MRLab.pck','wasmtime.dll','e_sqlite3.dll'):
        print('SEC_FILE',rel,digest(p))
    if p.suffix.lower() in ('.pfx','.key','.pem','.kdbx','.lnk','.url','.reg','.vbs','.bat','.cmd','.com','.msi','.psm1','.scr','.wsf','.hta','.js','.sh','.msix','.sys','.cpl'):
        print('SEC_REVIEW',rel)
    if p.name=='e_sqlite3.dll':
        m=re.search(rb'20\d\d-\d\d-\d\d \d\d:\d\d:\d\d [a-f0-9]{54,64}',p.read_bytes())
        if m: print('SEC_SQLITE',m.group().decode())
roots=['data_Workshop_windows_x86_64','tools/cli','tools/mcp']
tools=['MRLab.exe','tools/cli/Cli.exe','tools/mcp/Mcp.exe']
assert sorted(p for p in pe if p.endswith('.exe'))==sorted(tools+[r+'/createdump.exe' for r in roots])
for filename in ('createdump.exe','wasmtime.dll','e_sqlite3.dll','coreclr.dll'):
    assert len({digest(out/r/filename) for r in roots})==1,filename
assert sorted(p.name for p in out.rglob('*.ps1'))==['Bench-OS.ps1','Blink.ps1','Byte.ps1','Carry.ps1']
for p in out.rglob('*.ps1'):
    assert p.read_text(encoding='utf-8')==(Path('scripts')/p.name).read_text(encoding='utf-8')
print('SEC_ENTRYPOINTS_OK',len(pe),'PE files, all four scripts match pinned sources')
libs=set()
for manifest in out.rglob('*.deps.json'):
    d=json.loads(manifest.read_text(encoding='utf-8-sig'))
    entries=[n for n,props in d['libraries'].items() if props['type'] in ('package','runtimepack')]
    libs.update(entries)
    print('SEC_DEPS',manifest.name,len(entries),d['runtimeTarget']['name'])
assert libs
Path('packages.txt').write_text('\n'.join(sorted(libs))+'\n')
print('SEC_COMPONENTS',len(libs),[x for x in sorted(libs) if x.lower().startswith(('runtimepack','wasmtime','modelcontext','sqlite','microsoft.data.sqlite','godot','system.text.json','system.security.cryptography.xml'))])
for p in out.rglob('*.runtimeconfig.json'):
    options=json.loads(p.read_text(encoding='utf-8-sig'))['runtimeOptions']
    print('SEC_FRAMEWORK',p.name,options.get('includedFrameworks',options.get('framework')))
    if options.get('configProperties',{}).get('System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization'):
        print('SEC_REVIEW BinaryFormatter enabled',p.name)
