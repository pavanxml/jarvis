# Local sideload only. Never publish or commit this output. Every holder can recover the key.
# Build the normal unsigned package with build.ps1 first.
[CmdletBinding()]
param([Parameter(Mandatory)][SecureString]$Credential,[switch]$Lite)
$ErrorActionPreference='Stop'
$env:JAVA_HOME=Split-Path -Parent (Split-Path -Parent (Get-Command java.exe).Source)
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\36.0.0"
$folder=if($Lite){'v1.4.2-lite'}else{'v1.4.2'}
$name=if($Lite){'JARVIS-Lite'}else{'JARVIS'}
$base="$PSScriptRoot\build\$folder\raw.apk"
if(!(Test-Path -LiteralPath $base)){throw "Build version 1.4.2 first."}
$private=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'JarvisVoice\Private'
$directory=New-Item -ItemType Directory -Path $private -Force
if($directory.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Unexpected output path"}
# Limit new files here to the current Windows account.
$owner=[Security.Principal.WindowsIdentity]::GetCurrent().User
$acl=[Security.AccessControl.DirectorySecurity]::new()
$acl.SetOwner($owner)
$acl.SetAccessRuleProtection($true,$false)
$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($owner,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
[IO.FileSystemAclExtensions]::SetAccessControl($directory,$acl)
$actual=Get-Acl -LiteralPath $private
$rules=$actual.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])
if(!$actual.AreAccessRulesProtected -or $actual.GetOwner([Security.Principal.SecurityIdentifier]) -ne $owner -or
    $rules.Count -ne 1 -or $rules[0].IdentityReference -ne $owner -or $rules[0].AccessControlType -ne "Allow" -or
    $rules[0].FileSystemRights -ne "FullControl" -or $rules[0].InheritanceFlags -ne "ContainerInherit,ObjectInherit"){
    throw "Could not restrict access to the private output folder."
}
$target="$private\$name-1.4.2-Personal.apk"
if(Test-Path -LiteralPath $target){throw 'Move your existing personal APK out of the build directory first.'}
$id=[guid]::NewGuid().ToString('N')
$raw="$private\$id.raw"
$aligned="$private\$id.aligned"
$signed="$private\$id.signed"
$pw=Get-Content -LiteralPath "$HOME\.android\jarvis-pavanxml.dpapi" |ConvertTo-SecureString
try{
    Copy-Item -LiteralPath $base -Destination $raw
    $archive=[IO.Compression.ZipFile]::Open($raw,[IO.Compression.ZipArchiveMode]::Update)
    try{
        if($archive.GetEntry('assets/personal/gemini.key')){throw 'Expected a clean base APK.'}
        $bytes=[Text.Encoding]::ASCII.GetBytes([System.Net.NetworkCredential]::new('',$Credential).Password)
        if($bytes.Length -lt 25 -or $bytes.Length -gt 180 -or [Text.Encoding]::ASCII.GetString($bytes) -cnotmatch '\A[a-zA-Z0-9_.-]+\z'){
            throw 'Unexpected credential format.'
        }
        $entry=$archive.CreateEntry('assets/personal/gemini.key')
        $stream=$entry.Open()
        try{$stream.Write($bytes,0,$bytes.Length)}finally{$stream.Dispose()}
    }finally{$archive.Dispose();if($bytes){[Array]::Clear($bytes,0,$bytes.Length)}}
    & "$bt\zipalign.exe" -f -P 16 4 $raw $aligned
    if($LASTEXITCODE){throw 'Could not align the package.'}
    try{
        $env:JARVIS_STORE_PASS=[System.Net.NetworkCredential]::new('',$pw).Password
        & "$env:JAVA_HOME\bin\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks "$HOME\.android\jarvis-pavanxml.p12" --ks-pass env:JARVIS_STORE_PASS --v4-signing-enabled false --out $signed $aligned
        if($LASTEXITCODE){throw 'Could not sign the personal package.'}
    }finally{$env:JARVIS_STORE_PASS=$null}
    & "$env:JAVA_HOME\bin\java.exe" -jar "$bt\lib\apksigner.jar" verify $signed
    if($LASTEXITCODE){throw 'Signature verification failed.'}
    [IO.File]::Move($signed,$target)
    Write-Output 'Private APK signed and verified.'
}finally{
    foreach($f in @($raw,$aligned,$signed)){
        if(Test-Path -LiteralPath $f){Remove-Item -LiteralPath $f}
    }
}
