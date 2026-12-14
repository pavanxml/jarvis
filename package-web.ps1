# Keep the APK out of public so Android builds never include another APK.
$ErrorActionPreference='Stop'
$public=Join-Path $PSScriptRoot 'public'
$output=(New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\outputs").FullName
$apk=Get-Item -LiteralPath "$PSScriptRoot\releases\JARVIS-1.3.apk"
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\36.0.0"
$signer=& java -jar "$bt\lib\apksigner.jar" verify --print-certs $apk.FullName
if($LASTEXITCODE -ne 0 -or !($signer -match 'certificate SHA-256 digest: dfb91bbb76f91da9b20a1a731795bc1e20e4058d2f95fca11ef3efcad150e0fe')){
    throw 'Unexpected JARVIS signature'
}
$package=& "$bt\aapt2.exe" dump badging $apk.FullName
if($LASTEXITCODE -ne 0 -or !($package -match "^package: name='com\.pavanxml\.jarvisvoice'.*versionName='1\.3'")){
    throw 'Expected JARVIS 1.3'
}
$files=@{}
foreach($f in Get-ChildItem -LiteralPath $public -File){
    if($f.Name -ne '_headers' -and $f.Extension -notin '.js','.css','.png','.html','.woff2','.txt','.webmanifest','.xml'){
        throw "Unexpected file in public directory: $($f.Name)"
    }
    $files[$f.Name]=$f.FullName
}
$files['JARVIS-1.3.apk']=$apk.FullName
$zipPath="$output\JARVIS-web.zip"
$stream=[IO.File]::Create($zipPath)
try{
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($entry in $files.GetEnumerator()){
            $level=if($entry.Key.EndsWith('.apk')){[IO.Compression.CompressionLevel]::NoCompression}else{[IO.Compression.CompressionLevel]::Optimal}
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$entry.Value,$entry.Key,$level)
        }
    }finally{$zip.Dispose()}
}finally{$stream.Dispose()}
$check=[IO.Compression.ZipFile]::OpenRead($zipPath)
try{
    if($check.Entries.Count -ne $files.Count){throw 'Release file count does not match'}
    foreach($entry in $check.Entries){
        $stream=$entry.Open()
        try{
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $files[$entry.FullName]).Hash){
                throw "Unexpected content for $($entry.FullName)"
            }
        }finally{$stream.Dispose()}
    }
    "Verified $($files.Count) files in $zipPath"
}finally{$check.Dispose()}
