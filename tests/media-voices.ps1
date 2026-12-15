$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Speech
$format=[System.Speech.AudioFormat.SpeechAudioFormatInfo]::new(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
New-Item -ItemType Directory -Force checks\audio | Out-Null
$phrases=@('Hey Jarvis next reel','Hey Jarvis previous reel','Hey Jarvis change the reel','Hey Jarvis move that reel','Hey Jarvis swipe up','Hey Jarvis scroll down','Hey Jarvis next song','Hey Jarvis change the song','Hey Jarvis previous song','Hey Jarvis pause music','Hey Jarvis resume music','Hey Jarvis open YouTube','Next reel','Hey John next song','Hey Jarvis do not change the song',"Hey Jarvis don't skip this reel",'Please scroll down','Hey Jarvis what time is it','Hey Jarvis tell me a joke','Hey Jarvis skip this track','Hey Jarvis answer call','Hey Jarvis do not answer the call','Hey Jarvis')
$phrases | Set-Content -Encoding ASCII checks\audio\phrases.txt
$synth=[System.Speech.Synthesis.SpeechSynthesizer]::new()
try{
    foreach($info in $synth.GetInstalledVoices()){
        if(!$info.Enabled -or $info.VoiceInfo.Culture.Name -notlike 'en-*'){continue}
        $name=$info.VoiceInfo.Name
        $synth.SelectVoice($name)
        $i=0
        foreach($phrase in $phrases){
            $i++
            $synth.SetOutputToWaveFile("$PWD\checks\audio\$($name.Split(' ')[1])-$i.wav",$format)
            $synth.Speak($phrase)
            $synth.SetOutputToNull()
        }
        Write-Output "$name $i"
    }
}finally{$synth.Dispose()}
