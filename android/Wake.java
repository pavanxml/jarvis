package com.pavanxml.jarvisvoice;

import android.content.Context;
import android.os.Handler;
import android.os.Looper;
import org.vosk.Model;
import org.vosk.Recognizer;
import org.vosk.android.SpeechService;
import org.vosk.android.RecognitionListener;
import org.json.JSONObject;
import java.io.*;
import java.util.concurrent.*;
import java.util.zip.*;

// Wake detection runs on-device. The optional foreground service owns background use.
final class Wake {
    private static final ExecutorService worker=Executors.newSingleThreadExecutor();
    private static Model model;
    private final Handler main=new Handler(Looper.getMainLooper());
    private final Context context;
    private int generation;
    private SpeechService service;
    private Recognizer recognizer;

    Wake(Context context){this.context=context.getApplicationContext();}

    private static void load(Context context)throws IOException{
        if(model!=null)return;
        File base=new File(context.getNoBackupFilesDir(),"wake-v1");
        File complete=new File(base,"ready");
        if(!complete.isFile()){
            if(!base.isDirectory()&&!base.mkdirs())throw new IOException();
            try(ZipInputStream in=new ZipInputStream(new BufferedInputStream(context.getAssets().open("model.zip")))){
                byte[] buf=new byte[65536];
                ZipEntry next;
                while((next=in.getNextEntry())!=null){
                    if(next.isDirectory())continue;
                    File out=new File(base,next.getName());
                    if(!out.getCanonicalPath().startsWith(base.getCanonicalPath()+"/"))throw new IOException();
                    File parent=out.getParentFile();
                    if(!parent.isDirectory()&&!parent.mkdirs())throw new IOException();
                    try(FileOutputStream f=new FileOutputStream(out)){
                        int n;while((n=in.read(buf))!=-1)f.write(buf,0,n);
                    }
                }
            }
            complete.createNewFile();
        }
        model=new Model(new File(base,"vosk-model-small-en-us-0.15").getPath());
    }
    void stop(){
        generation++;
        if(service!=null){service.cancel();service.shutdown();service=null;}
        if(recognizer!=null){recognizer.close();recognizer=null;}
    }
    void start(Runnable ready,Runnable wake,Runnable failed){
        listen(ready,command->wake.run(),failed,false);
    }
    interface Command {void heard(String command);}
    void startCommands(Runnable ready,Command wake,Runnable failed){
        listen(ready,wake,failed,true);
    }
    private void listen(Runnable ready,Command wake,Runnable failed,boolean commands){
        stop();
        final int token=generation;
        worker.execute(()->{
            try{
                load(context);
                Recognizer rec=commands?new CommandRecognizer(model):new Recognizer(model,16000,"[\"hey jarvis\",\"hey jar vis\",\"hey jar vice\",\"hey jar viz\",\"[unk]\"]");
                main.post(()->{
                    if(token!=generation){rec.close();return;}
                    recognizer=rec;
                    try{
                        service=new SpeechService(rec,16000);
                        boolean started=service.startListening(new RecognitionListener(){
                            private void check(String data,String key){
                                if(token!=generation)return;
                                try{
                                    JSONObject result=new JSONObject(data);
                                    String heard=result.optString(key,"").trim();
                                    String command=commands&&result.has("command")?result.getString("command"):SpokenName.wakeCommand(heard);
                                    if(commands&&!result.has("command")&&command!=null&&SpokenName.answer(command))return;
                                    if(command!=null){
                                        stop();wake.heard(command);
                                    }
                                }catch(Exception ignored){}
                            }
                            public void onPartialResult(String s){if(!commands)check(s,"partial");}
                            public void onResult(String s){check(s,"text");}
                            public void onFinalResult(String s){check(s,"text");if(token==generation){stop();failed.run();}}
                            public void onError(Exception e){if(token==generation){stop();failed.run();}}
                            public void onTimeout(){if(token==generation){stop();failed.run();}}
                        });
                        if(!started){stop();failed.run();}else ready.run();
                    }catch(Exception|LinkageError e){stop();failed.run();}
                });
            }catch(Exception|LinkageError e){main.post(()->{if(token==generation)failed.run();});}
        });
    }
}
