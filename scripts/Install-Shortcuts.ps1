# Run from the extracted Windows package. Keep portable launches free of shell changes.
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'MRLab.exe'
foreach ($file in 'MRLab.exe', 'MRLab.pck') {
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $file) -PathType Leaf)) {
        throw "Extract the whole Windows package first. Missing $file."
    }
}

function Test-SimulatorShortcut($link) {
    return [IO.Path]::GetFileName($link.TargetPath) -eq 'MRLab.exe' -and !$link.Arguments
}

$shell = New-Object -ComObject WScript.Shell
$name = 'MR Electronics Simulator.lnk'
$shortName = 'Electronics Simulator.lnk'
$shortcuts = foreach ($location in 'Programs', 'DesktopDirectory') {
    $folder = [Environment]::GetFolderPath($location)
    if (!$folder) { throw "Windows could not locate $location." }
    $path = Join-Path $folder $name
    $alternate = Join-Path $folder $shortName
    if (!(Test-Path -LiteralPath $path) -and (Test-Path -LiteralPath $alternate -PathType Leaf) -and
        (Test-SimulatorShortcut ($shell.CreateShortcut($alternate)))) {
        $path = $alternate
    }
    $link = $shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and !(Test-SimulatorShortcut $link)) {
        throw "Existing shortcut has a different target or custom arguments. Check $path."
    }
    $link.Description = 'MR Electronics Simulator with Bench OS'
    $link
}

# Windows keeps a separate copy when the user pins the app. Update that
# link in place to retain its AppUserModelID. Never create a pin.
$roaming = [Environment]::GetFolderPath('ApplicationData')
if ($roaming) {
    $taskbar = Join-Path $roaming 'Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar'
    foreach ($file in $name, $shortName) {
        $path = Join-Path $taskbar $file
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        $pin = $shell.CreateShortcut($path)
        if (Test-SimulatorShortcut $pin) { $shortcuts += $pin }
    }
}

foreach ($link in $shortcuts) {
    $link.TargetPath = $exe
    $link.WorkingDirectory = $PSScriptRoot
    $link.IconLocation = "$exe,0"
    $link.Save()
    Write-Output $link.FullName
}
