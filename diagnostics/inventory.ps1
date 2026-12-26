$ErrorActionPreference = 'Stop'
$files = Get-ChildItem -LiteralPath bundle -Recurse -File
$check = $files | Where-Object { $_.Extension -in '.ps1','.exe' -or $_.Name -in @('coreclr.dll','System.Private.CoreLib.dll','e_sqlite3.dll','wasmtime.dll','hostfxr.dll','ModelContextProtocol.dll','GodotSharp.dll') }
foreach ($f in $check) {
    $sig = Get-AuthenticodeSignature -LiteralPath $f.FullName
    $version = $f.VersionInfo.FileVersion
    $signer = $sig.SignerCertificate.Subject
    $path = [IO.Path]::GetRelativePath((Resolve-Path bundle).Path,$f.FullName)
    Write-Output "SEC_SIGNATURE $path $version $($sig.Status) $signer"
    if ($f.Extension -eq '.exe') {
        $bytes = [IO.File]::ReadAllBytes($f.FullName)
        $manifest = [Text.Encoding]::ASCII.GetString($bytes)
        $level = [regex]::Match($manifest,'requestedExecutionLevel\s+[^>]{1,140}').Value
        Write-Output "SEC_MANIFEST $path $level"
    }
}
