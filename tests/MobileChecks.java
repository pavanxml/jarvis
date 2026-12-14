package com.pavanxml.jarvisvoice;
public final class MobileChecks {
    static int count;
    static void check(boolean ok,String msg){
        if(!ok)throw new AssertionError(msg);
        count++;
    }
    static void matches(String text,String kind,int amount){
        DeviceRequest d=DeviceRequest.parse(text);
        check(d!=null&&kind.equals(d.kind)&&d.value==amount,text);
    }
    public static void main(String[] args){
        PhoneRequest r=PhoneRequest.parse("Hey Jarvis, call Alex’s mobile");
        check("Alex".equals(r.target)&&r.line.equals("mobile"),"mobile suffix");
        PhoneRequest.Matches found=new PhoneRequest.Matches(r);
        found.add("Alex Lee","2025550101","mobile");found.add("Alex","2025550102","work");
        found.add("Alexander","2025550103","mobile");
        check(found.choices().size()==1&&"Alex Lee".equals(found.choices().get(0).name),"line and whole word");
        found.add("Alex Liu","2025550104","mobile");
        check(found.choices().size()==2,"same first name");
        found.add("Alex","+1 202-555-0105","mobile");found.add("Alex","+12025550105","mobile");
        check(found.choices().size()==1,"prefer exact and deduplicate");
        found.add("Alex","2025550106","mobile");
        check(found.choices().size()==2,"same full names require disambiguation");
        check(PhoneRequest.option("option two",2)==1&&PhoneRequest.option("three",2)<0,"selection");
        check(PhoneRequest.parse("Find contact Priya").kind==PhoneRequest.Kind.LOOKUP,"lookup");
        check(PhoneRequest.parse("WhatsApp to Alex saying Call Mom").body.equals("Call Mom"),"whatsapp");
        check(PhoneRequest.parse("text Alex saying Meet at five").body.equals("Meet at five"),"sms");
        check(PhoneRequest.parse("Dial +1 202 555 0101").kind==PhoneRequest.Kind.DIAL,"dial");
        check(PhoneRequest.spokenNumber("two zero two five five five zero one zero one").equals("2025550101"),"spoken digits");
        for(String invalid:new String[]{"911","112","*123#","2025550101,123","1234567;567","55555","01**2025550101","123456789123456789"}){
            check(PhoneRequest.number(invalid).isEmpty(),invalid);
        }
        for(String bad:new String[]{"do not call Alex","Call Alex on WhatsApp","don't call Alex","answer call","hey john call Alex","cancel","redial"}){
            check(PhoneRequest.parse(bad)==null,bad);
        }
        for(String bad:new String[]{"yes","no","cancel","do not call","call Alex","yes call mom","answer the call","not now",""})
            check(!PhoneRequest.confirmsCall(bad),bad);
        check(PhoneRequest.confirmsCall("Yes, call."),"positive confirmation");
        check(SpokenName.answer("Hey Jarvis, answer call"),"answer");
        check(SpokenName.answer("Answer the call!"),"answer alternative");
        for(String s:new String[]{"don't answer call","Answer call tomorrow","answer","do not answer the call","call","answer call and call mum"})
            check(!SpokenName.answer(s),s);
        check(SpokenName.extended("hey jarvis answer call","hey jarvis don't answer call")==null,"negative second pass");
        check(SpokenName.extended("hey jarvis [unk]","hey jarvis answer call")==null,"answer needs both passes");
        check("answer call".equals(SpokenName.extended("hey jarvis answer call","hey jarvis answer the call")),"two passes");
        check("call alex".equals(SpokenName.extended("hey jarvis call [unk]","hey job is called alex")),"call two passes");
        matches("Set an alarm for 7 AM","alarm",420);
        matches("Set an alarm for seven a m","alarm",420);
        matches("Set an alarm for 12:30 p.m.","alarm",750);
        matches("set an alarm for 12 am","alarm",0);
        matches("set an alarm for 15:30","alarm",930);
        matches("remind me to stretch in ten minutes","timer",600);
        matches("remind me to call Alex at 5 PM","alarm",1020);
        matches("Set a timer for 30 seconds","timer",30);
        matches("set a five minute timer","timer",300);
        matches("set timer for 0 seconds","badTime",0);
        matches("set alarm for 7","badTime",0);
        matches("set alarm for 33:12","badTime",0);
        matches("add apples to my shopping list","add",0);
        matches("read my shopping list","list",0);
        matches("remove apples from my shopping list","remove",0);
        matches("volume down","quieter",0);
        matches("Set volume to 40%","volume",40);
        matches("what is my battery level","battery",0);
        matches("pause music","pause",0);
        matches("play music","play",0);
        matches("next track","next",0);
        matches("Hey Jarvis, good morning","briefing",0);
        matches("Start my day","briefing",0);
        matches("remember that the car is in section four","note",0);
        matches("read my last note","readNote",0);
        matches("open my calendar","calendar",0);
        matches("Open contacts","contacts",0);
        matches("Open phone","dialer",0);
        matches("Open phone settings","settings",0);
        matches("Show volume settings","sound",0);
        matches("Open brightness settings","display",0);
        matches("weather in Chennai","search",0);
        for(String q:new String[]{"set volume to 120%","add apples from my shopping list","don't set a timer for 7 seconds","call Alex"})
            check(DeviceRequest.parse(q)==null,q);
        System.out.println(count+" mobile command and safety checks passed.");
    }
}
