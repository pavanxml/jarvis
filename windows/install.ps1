# Reproducible user-only install. No startup item, system PATH or cloud API key.
param([switch]$Test, [switch]$TestAI)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$base=Join-Path $env:LOCALAPPDATA 'Programs\Jarvis'
$downloads=Join-Path $base 'Setup'
$modelDir=Join-Path $base 'AI'
$serverDir=Join-Path $base 'llama'
$clientRoot=Join-Path $base 'Freefall'
$client=Join-Path $clientRoot 'PFiles64\Freefall\bin\freefall-windows.exe'
$server=Join-Path $serverDir 'llama-server.exe'
$exe=Join-Path $base 'JARVIS-Windows.exe'
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'JARVIS for Windows.lnk'
$marker=Join-Path $base 'jarvis-local.version'
if(!(Test-Path -LiteralPath $marker) -and ((Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $shortcut))) {
    throw 'An existing JARVIS application or shortcut was found. No files replaced.'
}
New-Item -Path $base,$downloads,$modelDir -ItemType Directory -Force|Out-Null

function Confirm-PackageHash([string]$Path,[string]$Expected) {
    if((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Expected){throw "Unexpected checksum for $Path"}
}
function Get-VerifiedPackage([string]$Url,[string]$Path,[string]$Expected) {
    if(!(Test-Path -LiteralPath $Path)){
        $partial="$Path.partial"
        & "$env:WINDIR\System32\curl.exe" --proto '=https' --proto-redir '=https' -fL --retry 2 --connect-timeout 25 -C - -o $partial $Url
        if($LASTEXITCODE){throw "Download failed. Rerun to resume $Path"}
        Confirm-PackageHash $partial $Expected
        Rename-Item -LiteralPath $partial -NewName (Split-Path $Path -Leaf)
    } else {Confirm-PackageHash $Path $Expected}
}
if(!(Test-Path -LiteralPath $client)) {
    $msi=Join-Path $downloads 'Freefall-windows-x64.msi'
    Get-VerifiedPackage 'https://github.com/walidboulanouar/freefall/releases/download/v0.3.0/Freefall-windows-x64.msi' $msi '3d8e58fe9de50db96f83176f8855cac56ed002b3a0c885660820832f03c96da9'
    $job=Start-Process -FilePath "$env:WINDIR\System32\msiexec.exe" -ArgumentList @('/a',('"'+$msi+'"'),'/qn','/norestart',('TARGETDIR="'+$clientRoot+'"')) -WindowStyle Hidden -Wait -PassThru
    if($job.ExitCode){throw "JARVIS core extraction failed with $($job.ExitCode)"}
}
Confirm-PackageHash $client 'B1505A9DB8569E5C6E1ABA9F542B2EE6A3ED99A486B2D28CBAB2E93AAF421C2B'
if(!(Test-Path -LiteralPath $server)) {
    $archive=Join-Path $downloads 'llama-b13504-bin-win-cpu-x64.zip'
    Get-VerifiedPackage 'https://github.com/ggml-org/llama.cpp/releases/download/b13504/llama-b13504-bin-win-cpu-x64.zip' $archive 'f8647c89d4667cfcde779ac2b748cf200972604cb6e3ecda672c04af958f2226'
    Expand-Archive -LiteralPath $archive -DestinationPath $serverDir
}
Confirm-PackageHash $server '6A4DDFBFD79C64297DF957D0CB8B7E5D51EF626B3594A0330B34486FA1B63552'
$repo='https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF/resolve/52d6c8ffea26cc873ac5ad116f8631268d7eb503/'
$name='Qwen3VL-2B-Instruct-Q4_K_M.gguf'
Get-VerifiedPackage ($repo+$name) (Join-Path $modelDir $name) '089d75c52f4b7ffc56ba998ffc50aae89fcafc755f9e7208aacca281dca6c2ae'
$name='mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf'
Get-VerifiedPackage ($repo+$name) (Join-Path $modelDir $name) 'f9a68fabba69c3b81e153367b2c7521030b0fa8bb0de400c9599c8e6725f9c82'

# Local speech correction. Only audio pipes are used at runtime.
$speechRoot=Join-Path $base 'Speech'
$speechZip=Join-Path $downloads 'speech-win-b5907.zip'
$speechExe=Join-Path $speechRoot 'Release\whisper-cli.exe'
if(!(Test-Path -LiteralPath $speechExe)){
    Get-VerifiedPackage 'https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip' $speechZip 'ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'
    Expand-Archive -LiteralPath $speechZip -DestinationPath $speechRoot
}
Confirm-PackageHash $speechExe '5D6DFED3346283B7DEDA6059540903C9FCFFB438BDB9691DBBEF8703215E74AB'
Get-VerifiedPackage 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.en-q5_1.bin' (Join-Path $speechRoot 'ggml-base.en-q5_1.bin') '4baf70dd0d7c4247ba2b81fafd9c01005ac77c2f9ef064e00dcf195d0e2fdd2f'

$source=Join-Path $PSScriptRoot '..\outputs'
& "$PSScriptRoot\build.ps1" -Destination $source -Test:$Test -TestAI:$TestAI
Copy-Item -LiteralPath (Join-Path $source 'JARVIS-Windows.exe') -Destination $exe
$check=Start-Process -FilePath $exe -ArgumentList '--check' -Wait -PassThru -WindowStyle Hidden
if($check.ExitCode){throw 'Installed JARVIS startup check failed.'}
Set-Content -LiteralPath $marker -Value 'JARVIS Windows / local AI 1.0' -Encoding Ascii
$ws=New-Object -ComObject WScript.Shell
$link=$ws.CreateShortcut($shortcut)
$link.TargetPath=$exe
$link.WorkingDirectory=$base
$link.Description='JARVIS voice control and on-device screen guidance'
$link.IconLocation="$exe,0"
$link.Save()
if($ws.CreateShortcut($shortcut).TargetPath -ne $exe){throw 'Shortcut verification failed.'}
Write-Output "Installed $exe"
Write-Output "Shortcut $shortcut"
