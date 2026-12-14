package com.pavanxml.jarvisvoice;
import org.vosk.Model;
import org.json.JSONObject;
import java.io.File;
import javax.sound.sampled.*;
import java.nio.*;
import java.util.Arrays;

// Desktop smoke test using synthetic WAVs, no device, calls or live contacts.
public final class SampleCommands {
  public static void main(String[] args)throws Exception{
    int answers=0,falseAnswers=0,misses=0,played=0;
    try(Model m=new Model("checks/vosk-model-small-en-us-0.15")){
      for(String name:new String[]{"David","Heera","Ravi"}){
        for(int i=0;i<16;i++){
          String file="checks/mobile"+name+i+".wav";
          try(AudioInputStream input=AudioSystem.getAudioInputStream(new File(file));
              CommandRecognizer rec=new CommandRecognizer(m)){
            byte[] pcm=input.readAllBytes();
            short[] buffer=new short[3200];StringBuilder result=new StringBuilder();
            for(int j=0;j<pcm.length+48000;j+=6400){
              Arrays.fill(buffer,(short)0);
              if(j<pcm.length)ByteBuffer.wrap(pcm,j,Math.min(6400,pcm.length-j)).order(ByteOrder.LITTLE_ENDIAN).asShortBuffer().get(buffer,0,Math.min(3200,(pcm.length-j)/2));
              if(rec.acceptWaveForm(buffer,3200)){
                JSONObject row=new JSONObject(rec.getResult());
                String cmd=row.has("command")?row.getString("command"):SpokenName.wakeCommand(row.optString("text",""));
                if(cmd!=null&&!row.has("command")&&SpokenName.answer(cmd))cmd=null;
                if(cmd!=null)result.append(cmd.isEmpty()?"<wake>":cmd);
              }
            }
            String got=result.toString();
            boolean expected=i==10||i==11;
            if(SpokenName.answer(got)){if(expected)answers++;else falseAnswers++;}
            if(expected&&!SpokenName.answer(got))misses++;
            if(i==3&&SpokenName.clean(got).equals("youtube"))played++;
            System.out.println(name+i+" -> "+got);
          }
        }
      }
    }
    System.out.println("Answers "+answers+"/6; false answers "+falseAnswers+"; YouTube "+played+"/3");
    if(falseAnswers!=0||misses!=0||played!=3)throw new AssertionError("Check speech sample output");
  }
}
