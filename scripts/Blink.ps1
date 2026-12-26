$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) ("Blink-" + [guid]::NewGuid() + ".mrlab")
$head = '{"operation":"create","title":"First blink"}' | & $cli project $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
function Invoke-FirmwareLab($query) {
    $reply = $query | ConvertTo-Json -Depth 10 -Compress | & $cli firmware $lab | ConvertFrom-Json
    if (!$reply.ok) { throw $reply.code }
    $reply
}
$experiment = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    commands = @(
        @{action='example'; name='Blink'}
        @{action='build'}
        @{action='break'; file='main.s'; line=6}
        @{action='run'}
        @{action='step'}
    )
}
$preview = Invoke-FirmwareLab $experiment
if ($preview.result.page.failed) { throw $preview.result.page.failed.error.message }
$experiment.operation = 'apply'
$experiment.requestId = [guid]::NewGuid().ToString()
$run = Invoke-FirmwareLab $experiment
$edge = $run.result.capture.events | Where-Object { $_.signal -eq 'GPIO19' -and $_.value -eq 1 }
if ($edge.ns -ne 4000 -or $edge.pc -ne 536936460 -or $edge.source.line -ne 6) {
    throw 'Expected a GPIO19 edge from line 6 at 4 microseconds'
}
$edge
$replay = Invoke-FirmwareLab @{operation='inspect'; revision=$run.revision}
if ($replay.result.capture.current.tick -ne 4) { throw 'Expected tick 4' }
"Saved $lab"
