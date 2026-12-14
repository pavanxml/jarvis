$ErrorActionPreference='Stop'
$base=Join-Path $PSScriptRoot 'deps'
New-Item -ItemType Directory -Force -Path $base | Out-Null
$progressPreference='SilentlyContinue'
$artifacts=@{
'vosk'='https://repo.maven.apache.org/maven2/com/alphacephei/vosk-android/0.3.75/vosk-android-0.3.75.aar'
'jna'='https://repo.maven.apache.org/maven2/net/java/dev/jna/jna/5.18.1/jna-5.18.1.aar'
'model'='https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip'
}
foreach($k in $artifacts.Keys){
  $url=$artifacts[$k]
  $zip="$base\$k.zip"
  if(!(Test-Path -LiteralPath $zip)){Invoke-WebRequest -Uri $url -TimeoutSec 150 -OutFile $zip}
  if($k -ne 'model'){
    $hash=([string](Invoke-RestMethod -Uri "$url.sha1")).Trim()
    if((Get-FileHash -Algorithm SHA1 $zip).Hash -ne $hash){throw "Checksum failed for $k"}
  }
  Get-FileHash -Algorithm SHA256 $zip | Select-Object Hash
  if($k -ne 'model' -and !(Test-Path -LiteralPath "$base\$k\classes.jar")){
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,"$base\$k")
  }
}
