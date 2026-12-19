# Optional, local-only detector for personal, noncommercial use.
# Unmodified openWakeWord v0.5.1 models by David Scripka et al.
# https://github.com/dscripka/openWakeWord (CC BY-NC-SA 4.0)
$ErrorActionPreference='Stop'
$destination=Join-Path $env:LOCALAPPDATA 'Programs\Jarvis\Wake'
$stage=Join-Path $PSScriptRoot '..\checks\windows\wake'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$models=@{
    'hey_jarvis_v0.1'='94A13CFE60075B132F6A472E7E462E8123EE70861BC3FB58434A73712EE0D2CB'
    'embedding_model'='70D164290C1D095D1D4EE149BC5E00543250A7316B59F31D056CFF7BD3075C1F'
    'melspectrogram'='BA2B0E0F8B7B875369A2C89CB13360FF53BAC436F2895CCED9F479FA65EB176F'
}
foreach($name in $models.Keys) {
    $file=Join-Path $stage "$name.onnx"
    if(!(Test-Path -LiteralPath $file)){
        & "$env:WINDIR\System32\curl.exe" --proto '=https' --proto-redir '=https' -fLsS --retry 2 "https://github.com/dscripka/openWakeWord/releases/download/v0.5.1/$name.onnx" -o $file
        if($LASTEXITCODE){throw "Could not download $name"}
    }
    if((Get-FileHash -LiteralPath $file).Hash -ne $models[$name]) {throw "Unexpected model hash for $name"}
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet publish "$PSScriptRoot\wake\JarvisWake.csproj" --nologo -c Release -o $stage --source https://api.nuget.org/v3/index.json --verbosity quiet
if($LASTEXITCODE){throw 'Could not build the optional wake detector.'}
& "$stage\JarvisWake.exe" --check
if($LASTEXITCODE){throw 'The wake models could not load on this PC.'}
New-Item -ItemType Directory -Force -Path $destination | Out-Null
foreach($file in 'JarvisWake.exe','JarvisWake.dll','JarvisWake.runtimeconfig.json','JarvisWake.deps.json','Microsoft.ML.OnnxRuntime.dll','hey_jarvis_v0.1.onnx','embedding_model.onnx','melspectrogram.onnx'){
    Copy-Item -LiteralPath (Join-Path $stage $file) -Destination $destination
}
Copy-Item -LiteralPath "$PSScriptRoot\wake\NOTICE.txt" -Destination $destination
$nuget=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
foreach($notice in 'LICENSE.txt','ThirdPartyNotices.txt'){
    Copy-Item -LiteralPath (Join-Path $nuget "microsoft.ml.onnxruntime.managed\1.16.3\$notice") -Destination $destination
}
& "$destination\JarvisWake.exe" --check
if($LASTEXITCODE){throw 'Installed wake detector check failed.'}
