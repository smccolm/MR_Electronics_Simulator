"""Compare native redistributables with the official packages. No archive is executed."""
import hashlib,json,zipfile,urllib.request,shutil
from pathlib import Path
root=Path('bundle')/'tools'/'cli'
d=json.loads((root/'Cli.deps.json').read_text(encoding='utf-8-sig'))
packages=dict(k.split('/',1) for k in d['libraries'])
for config in root.glob('*.runtimeconfig.json'):
    runtime=json.loads(config.read_text(encoding='utf-8-sig'))['runtimeOptions']['includedFrameworks'][0]['version']
print('SEC_NATIVE_SOURCES',runtime,[(k,v) for k,v in packages.items() if 'sqlite' in k.lower() or 'wasmtime' in k.lower()])
def compare(package,version,filenames):
    n=package.lower()
    uri='https://api.nuget.org/v3-flatcontainer/'+n+'/'+version+'/'+n+'.'+version+'.nupkg'
    path=Path(n+'.nupkg')
    with urllib.request.urlopen(uri,timeout=90) as source,path.open('wb') as dest:shutil.copyfileobj(source,dest)
    with zipfile.ZipFile(path) as f:
        for name in filenames:
            options=[p for p in f.namelist() if p.endswith('/'+name) and 'win-x64/' in p.lower()]
            if not options:print('SEC_NO_REFERENCE',package,name);continue
            actual=hashlib.sha256((root/name).read_bytes()).digest()
            assert any(hashlib.sha256(f.read(p)).digest()==actual for p in options), name
            print('SEC_NATIVE_OK',name,package,version)
compare('Microsoft.NETCore.App.Runtime.win-x64',runtime,['createdump.exe','coreclr.dll','hostfxr.dll','clrjit.dll'])
compare('Wasmtime',packages['Wasmtime'],['wasmtime.dll'])
for package,version in packages.items():
    if package.lower() in ('sqlitepclraw.lib.e_sqlite3','sourcegear.sqlite3','sourcegear.sqlite3.windows','sqlitepclraw.lib.e_sqlite3.win'):
        compare(package,version,['e_sqlite3.dll'])
