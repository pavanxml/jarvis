package com.pavanxml.jarvisvoice;

import org.vosk.Model;
import org.vosk.Recognizer;
import org.json.JSONObject;
import java.io.IOException;
import java.util.Arrays;

// A small wake grammar runs continuously. Only a detected wake phrase lets
// a longer utterance reach the on-device, free-vocabulary recognizer.
final class CommandRecognizer extends Recognizer {
    private final Model model;
    private final short[] samples=new short[16000*12];
    private int count,cursor,extra;
    private Recognizer second;
    private String gate,finalResult="{}";
    CommandRecognizer(Model model)throws IOException {
        super(model,16000,"[\"hey jarvis\",\"open youtube\",\"open you tube\",\"open whats app\",\"open google\",\"open chrome\",\"call mom\",\"call dad\",\"call\",\"answer call\",\"answer the call\",\"do not answer\",\"don't answer\",\"stop\",\"please\",\"next reel\",\"previous reel\",\"change the reel\",\"move that reel\",\"next real\",\"previous real\",\"next video\",\"next short\",\"skip this reel\",\"swipe up\",\"swipe down\",\"scroll up\",\"scroll down\",\"next song\",\"previous song\",\"skip this track\",\"change the song\",\"play music\",\"pause music\",\"resume music\",\"what time is it\",\"tell me a joke\",\"good morning\",\"hello\",\"cancel\",\"[unk]\"]");
        this.model=model;
    }
    @Override public boolean acceptWaveForm(short[] input,int length){
        if(second!=null){
            extra+=length;
            if(second.acceptWaveForm(input,length))return complete(second.getResult());
            if(extra>=16000*9)return complete(second.getFinalResult());
            return false;
        }
        int first=Math.min(length,samples.length-cursor);
        System.arraycopy(input,0,samples,cursor,first);
        if(length>first)System.arraycopy(input,first,samples,0,length-first);
        cursor=(cursor+length)%samples.length;
        count=Math.min(samples.length,count+length);
        if(!super.acceptWaveForm(input,length))return false;
        String raw=super.getResult();
        finalResult="{}";
        try{
            String heard=new JSONObject(raw).optString("text","").trim();
            if(!SpokenName.hasWake(heard))return true;
            String simple=SpokenName.wakeCommand(heard);
            if(simple!=null&&!SpokenName.answer(simple)){finalResult=raw;return true;}
            // Incoming calls need the precise command in both recognition passes.
            String answerGrammar="[\"hey jarvis answer call\",\"hey jarvis answer the call\",\"hey jarvis do not answer the call\",\"hey jarvis don't answer call\",\"hey jarvis cancel\",\"hey john\",\"ignore call\",\"decline call\",\"[unk]\"]";
            gate=heard;extra=0;
            second=simple!=null?new Recognizer(model,16000,answerGrammar):new Recognizer(model,16000);
            short[] audio=new short[count];
            int start=count==samples.length?cursor:0;
            System.arraycopy(samples,start,audio,0,count-start);
            if(start>0)System.arraycopy(samples,0,audio,count-start,start);
            // The narrow grammar can report an endpoint in the middle of
            // an unknown phrase. Keep feeding the full recognizer until silence.
            boolean done;
            try{done=second.acceptWaveForm(audio,count);}finally{Arrays.fill(audio,(short)0);}
            if(done)return complete(second.getResult());
            return false;
        }catch(Exception ex){releaseSecond();return true;}
        finally{Arrays.fill(samples,0,count,(short)0);count=cursor=0;}
    }
    private void releaseSecond(){if(second!=null){second.close();second=null;}}
    private boolean complete(String result){
        try{
            String command=SpokenName.extended(gate,new JSONObject(result).optString("text","").trim());
            if(command!=null)finalResult=new JSONObject().put("text","hey jarvis").put("command",command).toString();
        }catch(Exception ignored){finalResult="{}";}
        finally{releaseSecond();}
        return true;
    }
    @Override public String getResult(){return finalResult;}
    @Override public String getPartialResult(){return "{}";}
    @Override public String getFinalResult(){return "{}";}
    @Override public void close(){releaseSecond();Arrays.fill(samples,(short)0);super.close();}
}
