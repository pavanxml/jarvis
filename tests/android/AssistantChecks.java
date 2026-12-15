package com.pavanxml.jarvisvoice;

import android.app.*;
import android.content.*;
import android.media.*;
import android.media.session.*;
import android.os.*;
import android.provider.*;
import org.json.*;
import org.vosk.Model;
import java.io.*;
import java.nio.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.zip.*;

// Test-only instrumentation on a clean, disposable emulator. The test APK
// owns the synthetic clips. It never calls a real number or sends messages.
public final class AssistantChecks extends Instrumentation {
    int passed;
    final Bundle output=new Bundle();
    Context c;
    void check(boolean ok,String what){
        if(!ok)throw new AssertionError(what);
        passed++;
    }
    void stage(String name){
        Bundle b=new Bundle();b.putString("stream","\n"+name+"\n");sendStatus(1,b);
    }
    @Override public void onCreate(Bundle args){super.onCreate(args);start();}
    @Override public void onStart(){
        c=getTargetContext();
        try{
            check(Build.FINGERPRINT.contains("generic")||Build.MODEL.contains("sdk_gphone"),"QA emulator only");
            checks();stage("Android intents, privacy and response parsing passed");
            try{music();stage("Media session callbacks passed");}catch(AssertionError ex){stage("Media issue "+ex.getMessage());speech();throw ex;}
            speech();
            output.putString("stream","\nPASS "+passed+" Android checks\n");
            finish(Activity.RESULT_OK,output);
        }catch(Throwable t){
            output.putString("stream","\nFAIL after "+passed+" checks: "+android.util.Log.getStackTraceString(t));
            finish(Activity.RESULT_CANCELED,output);
        }
    }
    Intent intent(String phrase){return DeviceTools.external(c,DeviceRequest.parse(phrase));}
    void checks()throws Exception{
        check(!Gemini.enabled()&&!AssistantEngine.online(c)&&!HomeControl.paired(c),"private defaults");
        check(!WakeService.enabled()&&!ReelService.enabled()&&!WakeService.readyForGesture(),"gesture gate");
        check(!CallControl.enabled(c),"answering default");
        for(boolean next:new boolean[]{true,false}){
            android.accessibilityservice.GestureDescription gesture=ReelService.gesture(new android.graphics.Rect(0,0,720,1440),next);
            check(gesture.getStrokeCount()==1,"one stroke");
            android.accessibilityservice.GestureDescription.StrokeDescription stroke=gesture.getStroke(0);
            android.graphics.PathMeasure path=new android.graphics.PathMeasure(stroke.getPath(),false);
            float[] first=new float[2],last=new float[2];
            path.getPosTan(0,first,null);path.getPosTan(path.getLength(),last,null);
            check(first[0]==last[0]&&first[0]>200&&first[0]<480,"no side controls");
            check(next?first[1]>last[1]:first[1]<last[1],"swipe direction");
        }
        final String[] result={null};ReelService.move(true,message->result[0]=message);
        check(result[0]!=null&&result[0].contains("Enable"),"disabled gesture");
        check(Gemini.extract(new JSONObject("{candidates:[{content:{parts:[{text:'turn on the lights'}]}}]}")).equals("turn on the lights")&&!HomeControl.paired(c),"untrusted answer is text");
        check(DeviceRequest.parse("what is 12+7").label.equals("19"),"compact maths");
        check(intent("set a timer for five minutes").getIntExtra(AlarmClock.EXTRA_LENGTH,-1)==300,"timer");
        check(intent("set an alarm for 7 am").getIntExtra(AlarmClock.EXTRA_HOUR,-1)==7,"alarm");
        Intent event=intent("schedule meeting called maths tomorrow at 2 pm");
        check(Intent.ACTION_INSERT.equals(event.getAction())&&"maths".equals(event.getStringExtra(CalendarContract.Events.TITLE)),"event");
        Calendar when=Calendar.getInstance();when.setTimeInMillis(event.getLongExtra(CalendarContract.EXTRA_EVENT_BEGIN_TIME,0));
        check(when.get(Calendar.HOUR_OF_DAY)==14&&when.after(Calendar.getInstance()),"calendar time");
        check(intent("traffic to Mumbai").getDataString().contains("destination=mumbai"),"maps");
        check(intent("show my Amazon orders").getDataString().endsWith("/order-history"),"review only");
        check(intent("play jazz radio")!=null,"music search");
        check(HomeControl.validServer("https://home.example.com:8123"),"server");
        for(String u:new String[]{"http://home.invalid","https://a@host","https://server/path","https://host?x=1","https://host#abc","file:///data","https://host:0"})
            check(!HomeControl.validServer(u),"reject "+u);
        check(HomeControl.validEntity("light","light.desk"),"device");
        for(String id:new String[]{"all","light.all","light.bulb,light.other","lock.door","light.kitchen/.."})check(!HomeControl.validEntity("light",id),id);
        check(HomeControl.send(c,DeviceRequest.parse("turn off the TV")).contains("Connect"),"unpaired");
        check(Gemini.ask("sample").contains("Connect"),"disconnected");
        check(Gemini.request("sample").getJSONArray("contents").length()==1,"question only");
        check(Gemini.extract(new JSONObject("{candidates:[{content:{parts:[{thought:true,text:'hidden'},{text:'Test answer'}]}}]}")).equals("Test answer"),"text only");
        check(Gemini.extract(new JSONObject()).contains("no answer"),"empty answer");
        check(AssistantEngine.summary(new JSONObject("{query:{pages:{a:{extract:'Example summary.'}}}}")).endsWith("Example summary."),"wiki");
        check(AssistantEngine.forecast("City",new JSONObject("{current:{temperature_2m:24},daily:{temperature_2m_max:[30,31],temperature_2m_min:[18,19],precipitation_probability_max:[30,72]}}"),1).contains("72 percent"),"forecast");
        check(DeviceTools.apply(c,new DeviceRequest("battery")).contains("Battery"),"battery");
        check(DeviceTools.apply(c,new DeviceRequest("briefing")).contains("shopping"),"briefing");
    }
    void music()throws Exception{
        final LinkedBlockingQueue<String> results=new LinkedBlockingQueue<>();
        MediaSession session=new MediaSession(c,"JARVIS QA");
        session.setCallback(new MediaSession.Callback(){
            @Override public boolean onMediaButtonEvent(Intent event){
                android.view.KeyEvent key=event.getParcelableExtra(Intent.EXTRA_KEY_EVENT);
                android.util.Log.i("JarvisTest","button "+key.getKeyCode()+" action "+key.getAction());
                return super.onMediaButtonEvent(event);
            }
            @Override public void onSkipToNext(){results.add("next");}
            @Override public void onSkipToPrevious(){results.add("previous");}
            @Override public void onPause(){results.add("pause");}
            @Override public void onPlay(){results.add("play");}
        },new Handler(Looper.getMainLooper()));
        session.setFlags(MediaSession.FLAG_HANDLES_MEDIA_BUTTONS|MediaSession.FLAG_HANDLES_TRANSPORT_CONTROLS);
        session.setPlaybackState(new PlaybackState.Builder().setActions(PlaybackState.ACTION_PLAY|PlaybackState.ACTION_PAUSE|PlaybackState.ACTION_SKIP_TO_NEXT|PlaybackState.ACTION_SKIP_TO_PREVIOUS)
            .setState(PlaybackState.STATE_PLAYING,0,1).build());
        // A looping silent buffer lets Android route media keys to this test session.
        AudioTrack track=new AudioTrack(AudioManager.STREAM_MUSIC,16000,AudioFormat.CHANNEL_OUT_MONO,AudioFormat.ENCODING_PCM_16BIT,32000,AudioTrack.MODE_STATIC);
        try{
            track.write(new byte[32000],0,32000);track.setLoopPoints(0,16000,-1);
            session.setActive(true);track.play();Thread.sleep(2400);
            for(String s:new String[]{"change the song","previous track","pause music","resume music"}){
                DeviceRequest r=DeviceRequest.parse(s);
                DeviceTools.apply(c,r);
                String received=results.poll(4,TimeUnit.SECONDS);
                check(r.kind.equals(received),s+" received "+received);
            }
        }finally{track.release();session.release();}
    }
    void speech()throws Exception{
        File base=new File(c.getCacheDir(),"speech-check");
        if(!base.isDirectory()&&!base.mkdirs())throw new IOException();
        try(ZipInputStream in=new ZipInputStream(c.getAssets().open("model.zip"))){
            ZipEntry e;
            byte[] buffer=new byte[65536];
            while((e=in.getNextEntry())!=null){
                if(e.isDirectory())continue;
                File f=new File(base,e.getName());
                if(!f.getCanonicalPath().startsWith(base.getCanonicalPath()+"/"))throw new IOException();
                f.getParentFile().mkdirs();
                try(FileOutputStream out=new FileOutputStream(f)){int n;while((n=in.read(buffer))!=-1)out.write(buffer,0,n);}
            }
        }
        try(Model model=new Model(new File(base,"vosk-model-small-en-us-0.15").getPath())){
            String[] expect={"reelNext","reelPrevious","reelNext","reelNext","reelNext","reelNext","next","next","previous","pause","play","youtube","","","","","","whattimeisit","joke","next","answercall","","wake"};
            List<String> failures=new ArrayList<>();
            int clips=0;
            for(String file:getContext().getAssets().list("")){
                if(!file.endsWith(".wav"))continue;
                clips++;
                int i=Integer.parseInt(file.substring(file.indexOf('-')+1,file.indexOf('.')))-1;
                StringBuilder got=new StringBuilder();
                try(InputStream input=getContext().getAssets().open(file);CommandRecognizer rec=new CommandRecognizer(model)){
                    ByteArrayOutputStream wav=new ByteArrayOutputStream();
                    byte[] bytes=new byte[6400];int n;
                    while((n=input.read(bytes))!=-1)wav.write(bytes,0,n);
                    wav.write(new byte[48000]);
                    byte[] data=wav.toByteArray();
                    int offset=0;
                    for(int p=12;p+8<data.length;p+=8+n){
                        n=ByteBuffer.wrap(data,p+4,4).order(ByteOrder.LITTLE_ENDIAN).getInt();
                        if(new String(data,p,4,"ASCII").equals("data")){offset=p+8;break;}
                    }
                    if(offset==0)throw new IOException("Missing WAV data");
                    ShortBuffer buf=ByteBuffer.wrap(data,offset,data.length-offset).order(ByteOrder.LITTLE_ENDIAN).asShortBuffer();
                    short[] samples=new short[3200];
                    while(buf.hasRemaining()){
                        int len=Math.min(buf.remaining(),samples.length);
                        buf.get(samples,0,len);
                        if(!rec.acceptWaveForm(samples,len))continue;
                        JSONObject row=new JSONObject(rec.getResult());
                        String cmd=row.has("command")?row.getString("command"):SpokenName.wakeCommand(row.optString("text",""));
                        if(cmd==null||(!row.has("command")&&SpokenName.answer(cmd)))continue;
                        DeviceRequest r=DeviceRequest.parse(cmd);
                        got.append(cmd.isEmpty()?"wake":r==null?SpokenName.clean(cmd):r.kind);
                    }
                }
                if(!expect[i].equals(got.toString()))failures.add(file+" expected "+expect[i]+" got "+got);
                else passed++;
            }
            check(clips>=46,"missing speech test assets");
            check(failures.isEmpty(),failures.toString());
        }
    }
}
