import sys, os, wave, json
sys.path.insert(0, 'checks')
import vosk
vosk.SetLogLevel(-1)
model=vosk.Model('checks/vosk-model-small-en-us-0.15')
terms=['hey jarvis','hey jar vis','hey jar vice','hey jar viz','[unk]']
print({t:model.vosk_model_find_word(t) for t in 'hey jarvis jar vis vice viz'.split()})
for path in sorted(os.listdir('checks')):
    if not path.endswith('.wav'):continue
    with wave.open('checks/'+path, 'rb') as f:
        r=vosk.KaldiRecognizer(model,16000,json.dumps(terms))
        hits=[]
        audio=f.readframes(f.getnframes())+b'\0'*32000
        for i in range(0,len(audio),6400):
            final=r.AcceptWaveform(audio[i:i+6400])
            txt=json.loads(r.Result() if final else r.PartialResult()).get('text' if final else 'partial','')
            if txt and txt not in hits: hits.append(txt)
        print(path,hits,'trigger:',any(t in terms[:-1] for t in hits))
