# Run from the extracted Windows package. Keep portable launches free of shell changes.
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'MRLab.exe'
foreach ($file in 'MRLab.exe', 'MRLab.pck') {
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $file) -PathType Leaf)) {
        throw "Extract the whole Windows package first. Missing $file."
    }
}

$shell = New-Object -ComObject WScript.Shell
$shortcuts = foreach ($location in 'Programs', 'DesktopDirectory') {
    $folder = [Environment]::GetFolderPath($location)
    if (!$folder) { throw "Windows could not locate $location." }
    $path = Join-Path $folder 'MR Electronics Simulator.lnk'
    $link = $shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and
        ((Split-Path -Leaf $link.TargetPath) -ne 'MRLab.exe' -or $link.Arguments)) {
        throw "Existing shortcut has a different target or custom arguments. Check $path."
    }
    $link
}

foreach ($link in $shortcuts) {
    $link.TargetPath = $exe
    $link.WorkingDirectory = $PSScriptRoot
    $link.IconLocation = "$exe,0"
    $link.Description = 'MR Electronics Simulator with Bench OS'
    $link.Save()
    Write-Output $link.FullName
}
