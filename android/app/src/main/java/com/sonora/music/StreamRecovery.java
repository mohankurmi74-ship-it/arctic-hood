package com.sonora.music;

/** Per-recording recovery. All times use elapsedRealtime, including while locked. */
final class StreamRecovery {
    enum Action { WAIT, RESUME, SWITCH, FAIL }
    private long lastProgress, healthySince, lastBuffered;
    private int bufferedEnd;
    private int attempts;
    private boolean nudged, standard;
    private String fault;

    void start(long now) {
        attempts=0;
        standard=false;
        resetTimer(now);
    }
    void resetTimer(long now) {
        lastProgress=lastBuffered=now;
        bufferedEnd=-1;
        healthySince=0;
        nudged=false;
        fault=null;
    }
    void advanced(long now) {
        if(healthySince==0 || now-lastProgress>2500)healthySince=now;
        lastProgress=now;
        nudged=false;
        fault=null;
        // A later, unrelated interruption gets its own retry budget.
        if(now-healthySince>=15000)attempts=0;
    }
    // A refill is progress too, but a growing buffer must not hide a frozen decoder forever.
    void buffering(long now,int endMs) {
        if(endMs>bufferedEnd+200){bufferedEnd=endMs;lastBuffered=now;}
    }
    void error(String code) { fault=code; }
    String reason() { return fault==null?"no progress":fault; }
    boolean standard() { return standard; }
    String origin() { return standard?"https://www.youtube.com":"https://music.youtube.com"; }
    String url(String id,int target) {
        return origin()+"/watch?v="+id+(target>=1000?"&t="+(target/1000)+"s":"");
    }
    Action poll(long now,boolean active,boolean ready) {
        if(!active){resetTimer(now);return Action.WAIT;}
        long idle=now-lastProgress;
        boolean filling=now-lastBuffered<2500&&idle<14000;
        // Allow the current player to replace a transient media source without navigating away.
        if(ready&&!nudged&&(idle>=2000||fault!=null)){
            nudged=true;
            return Action.RESUME;
        }
        if(ready&&fault!=null&&idle<2400)return Action.WAIT;
        if(fault==null && (idle<(ready?6500:22000)||filling)){
            return Action.WAIT;
        }
        if(attempts>=2)return Action.FAIL;
        attempts++;
        standard=!standard;
        resetTimer(now);
        return Action.SWITCH;
    }
}
