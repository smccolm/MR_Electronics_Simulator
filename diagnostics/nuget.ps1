$ErrorActionPreference = 'Stop'
$root = (dotnet --list-sdks | Select-Object -Last 1)
if ($root -notmatch '^(\S+) \[(.+)\]') { throw 'Missing SDK' }
$assembly = Join-Path $Matches[2] $Matches[1] 'NuGet.Versioning.dll'
Add-Type -Path $assembly
$packages = @{}
foreach($entry in (Get-Content -LiteralPath packages.txt)) {
    $name,$version = $entry -split '/',2
    $packages[$name]=@($packages[$name]) + @($version)
}
$index=Invoke-RestMethod 'https://api.nuget.org/v3/index.json' -MaximumRetryCount 2
$url=($index.resources | Where-Object { $_.'@type' -like 'VulnerabilityInfo/*' } | Select-Object -First 1).'@id'
if (!$url.StartsWith('https://api.nuget.org/')) { throw 'No advisory index' }
$pages=Invoke-RestMethod $url -MaximumRetryCount 2
if (!$pages.Count) { throw 'No advisory data' }
$hits=0
$records=0
foreach ($page in $pages) {
    $address=$page.'@id'
    if (!$address.StartsWith('https://api.nuget.org/')) {throw 'Unexpected feed'}
    Write-Output "SEC_FEED $($page.'@name') $($page.'@updated')"
    $response=Invoke-WebRequest $address -MaximumRetryCount 2
    $advisories=$response.Content | ConvertFrom-Json -AsHashtable
    $records+=$advisories.Count
    foreach ($item in $packages.GetEnumerator()) {
        foreach ($warning in $advisories[$item.Key.ToLowerInvariant()]) {
            if (!$warning) {continue}
            $range=[NuGet.Versioning.VersionRange]::Parse($warning.versions)
            foreach($number in $item.Value) {
                if (!$number) {continue}
                if ($range.Satisfies([NuGet.Versioning.NuGetVersion]::Parse($number))) {
                    $hits++
                    Write-Output "SEC_ADVISORY $($item.Key) $number $($warning.severity) $($warning.url)"
                }
            }
        }
    }
}
if ($records -lt 100) { throw 'Incomplete feed' }
Write-Output "SEC_NUGET_SUMMARY packages=$($packages.Count) records=$records matches=$hits"
