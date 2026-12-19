# Optional offline English (India) recognizer. No system speech settings.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage=Join-Path $PSScriptRoot '..\checks\windows\accent'
$dest=Join-Path $env:LOCALAPPDATA 'Programs\Jarvis\Speech\India'
New-Item -ItemType Directory -Force -Path $stage,$dest | Out-Null
function Install-VoiceArchive([string]$url,[string]$hash,[bool]$native) {
    $archive=Join-Path $stage ($url.Split('/')[-1])
    if(!(Test-Path -LiteralPath $archive)) {
        curl.exe -fSsL --proto '=https' --proto-redir '=https' --retry 2 -o $archive $url
        if($LASTEXITCODE){throw 'Speech package download failed'}
    }
    if((Get-FileHash -LiteralPath $archive).Hash -ne $hash){throw 'Speech package verification failed'}
    $zip=[IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach($entry in $zip.Entries) {
            if(!$entry.Name){continue}
            if($native) {
                if($entry.FullName -notmatch '^build/lib/win-x64/[^/]+\.dll$'){continue}
                $out=Join-Path $dest $entry.Name
            } else {
                if($entry.FullName -notmatch '^vosk-model-small-en-in-0\.4/[\w./-]+$' -or $entry.FullName.Contains('..')){throw 'Unexpected speech model path'}
                $out=Join-Path $dest $entry.FullName
            }
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$out,$true)
        }
    } finally {$zip.Dispose()}
}
Install-VoiceArchive 'https://api.nuget.org/v3-flatcontainer/vosk/0.3.38/vosk.0.3.38.nupkg' 'D01F96E306F3B6ABD68BD0EEF6D8AACB15C870B7873A74074C775B13DD50397F' $true
Install-VoiceArchive 'https://alphacephei.com/vosk/models/vosk-model-small-en-in-0.4.zip' '20663DCAC4D5CB783A579C54D98339344A688E4EC6E1B4A4B059FD1235454CC7' $false
Copy-Item -LiteralPath "$PSScriptRoot\..\android\Apache-2.0.txt" -Destination $dest
Set-Content -LiteralPath "$dest\NOTICE.txt" -Value 'Vosk API 0.3.38 and vosk-model-small-en-in-0.4 by Alpha Cephei (Apache 2.0). https://alphacephei.com/vosk/models'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /target:exe /optimize+ /reference:System.Web.Extensions.dll "/out:$dest\JarvisIndia.exe" "$PSScriptRoot\accent\Check.cs"
if($LASTEXITCODE){throw 'Could not build local English recognizer'}
Push-Location -LiteralPath $dest
try {
    & .\JarvisIndia.exe --check
    if($LASTEXITCODE){throw 'Indian English model did not load'}
} finally { Pop-Location }
