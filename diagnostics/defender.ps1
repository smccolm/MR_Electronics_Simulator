$ErrorActionPreference = 'Stop'
$st=Get-MpComputerStatus
Write-Output "SEC_DEFENDER_STATUS enabled=$($st.AntivirusEnabled) engine=$($st.AMEngineVersion) signatures=$($st.AntivirusSignatureVersion) age=$($st.AntivirusSignatureAge)"
if (!$st.AntivirusEnabled) {throw 'Defender is not active on this hosted runner'}
if ($st.AntivirusSignatureAge -gt 1) {
    try {Update-MpSignature -UpdateSource MMPC} catch {Write-Output "SEC_DEFENDER_UPDATE unavailable"}
}
$st=Get-MpComputerStatus
Write-Output "SEC_DEFENDER_SIGNATURE version=$($st.AntivirusSignatureVersion) age=$($st.AntivirusSignatureAge)"
$tool = Get-ChildItem "$env:ProgramData\Microsoft\Windows Defender\Platform" -Filter MpCmdRun.exe -Recurse -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$exe = if($tool) {$tool.FullName} else {"$env:ProgramFiles\Windows Defender\MpCmdRun.exe"}
if (!(Test-Path -LiteralPath $exe)) {throw 'Scanner unavailable'}
$folder = (Resolve-Path bundle).Path
& $exe -Scan -ScanType 3 -File $folder -DisableRemediation
Write-Output "SEC_DEFENDER_EXIT $LASTEXITCODE"
if($LASTEXITCODE -ne 0) {throw 'Scan reported a finding or failed'}
