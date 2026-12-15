package com.pavanxml.jarvisvoice;

import android.content.*;
import android.os.*;
import android.speech.*;
import java.util.ArrayList;

// Single foreground utterance, shared by the launcher and optional voice keyboard.
final class Voice {
    interface Callback { void result(String error, String text); }
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Context context;
    private SpeechRecognizer active;
    Voice(Context c) { context=c; }

    void stop() {
        handler.removeCallbacksAndMessages(null);
        SpeechRecognizer old=active;
        active=null;
        if(old!=null) {old.cancel();old.destroy();}
    }
    private void finish(SpeechRecognizer source, Callback callback, String error, String text){
        if(active!=source) return;
        active=null;
        handler.removeCallbacksAndMessages(null);
        source.destroy();
        callback.result(error,text);
    }
    void start(String language, Callback callback){
        stop();
        try {
            if(!SpeechRecognizer.isRecognitionAvailable(context)){
                callback.result("unsupported","");return;
            }
            SpeechRecognizer rec=SpeechRecognizer.createSpeechRecognizer(context);
            active=rec;
            rec.setRecognitionListener(new RecognitionListener(){
                public void onResults(Bundle data){
                    ArrayList<String> lines=data.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
                    String text=lines==null||lines.isEmpty()?"":lines.get(0);
                    finish(rec,callback,text.isEmpty()?"no-speech":"",text);
                }
                public void onError(int n){
                    String e;
                    switch(n){
                        case SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS: e="not-allowed";break;
                        case SpeechRecognizer.ERROR_RECOGNIZER_BUSY: e="busy";break;
                        case SpeechRecognizer.ERROR_AUDIO: e="audio-capture";break;
                        case SpeechRecognizer.ERROR_NO_MATCH: e="no-match";break;
                        case SpeechRecognizer.ERROR_SPEECH_TIMEOUT: e="no-speech";break;
                        case SpeechRecognizer.ERROR_LANGUAGE_NOT_SUPPORTED:
                        case SpeechRecognizer.ERROR_LANGUAGE_UNAVAILABLE: e="language-not-supported";break;
                        default: e="network";
                    }
                    finish(rec,callback,e,"");
                }
                public void onReadyForSpeech(Bundle x){}
                public void onBeginningOfSpeech(){}
                public void onEndOfSpeech(){}
                public void onBufferReceived(byte[] x){}
                public void onRmsChanged(float x){}
                public void onPartialResults(Bundle x){}
                public void onEvent(int n, Bundle x){}
            });
            Intent i=new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                    .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL,RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                    .putExtra(RecognizerIntent.EXTRA_MAX_RESULTS,1)
                    .putExtra(RecognizerIntent.EXTRA_LANGUAGE,language);
            handler.postDelayed(()->finish(rec,callback,"no-speech",""),23000);
            rec.startListening(i);
        }catch(RuntimeException e){stop();callback.result("unsupported","");}
    }
}
