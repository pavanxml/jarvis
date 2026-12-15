$ErrorActionPreference='Stop'
$base=Join-Path $PSScriptRoot 'deps'
New-Item -ItemType Directory -Force -Path $base | Out-Null
$progressPreference='SilentlyContinue'
$artifacts=@{
'vosk'='https://repo.maven.apache.org/maven2/com/alphacephei/vosk-android/0.3.75/vosk-android-0.3.75.aar'
'jna'='https://repo.maven.apache.org/maven2/net/java/dev/jna/jna/5.18.1/jna-5.18.1.aar'
'model'='https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip'
}
$sha=@{
'vosk'='AB2F8B91AC8051561AA325546B35FED9A68B36B8121BAC5C6FB927525C4ADFAD'
'jna'='7F053E3EC99E14DD71259C82C1C8A02738D64A13C31226B2ACC170F3060951E0'
'model'='30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498'
}
foreach($k in $artifacts.Keys){
    $zip="$base\$k.zip"
    if(!(Test-Path -LiteralPath $zip)){Invoke-WebRequest -Uri $artifacts[$k] -TimeoutSec 150 -OutFile $zip}
    if((Get-FileHash -LiteralPath $zip).Hash -ne $sha[$k]){throw "Unexpected SHA-256 for $k"}
    if($k -eq "model"){continue}
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try{
        $paths=@('classes.jar')
        $lib=if($k -eq 'vosk'){'libvosk.so'}else{'libjnidispatch.so'}
        foreach($abi in 'arm64-v8a','armeabi-v7a','x86_64','x86'){$paths+="jni/$abi/$lib"}
        foreach($path in $paths){
            $entry=$archive.GetEntry($path)
            if(!$entry){throw "Missing library $path"}
            $file=Join-Path "$base\$k" $path
            if(!(Test-Path -LiteralPath $file)){
                New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file)
            }
            $stream=$entry.Open()
            try{$hash=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
            if((Get-FileHash -LiteralPath $file).Hash -ne $hash){throw "Unverified $path in $k"}
        }
    }finally{$archive.Dispose()}
}
