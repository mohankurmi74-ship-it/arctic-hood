package com.sonora.music;

/** A call may interrupt loading as well as audible music. Only resume that interrupted intent. */
final class CallGate {
    boolean active;
    private boolean pending;
    boolean enter(boolean requested){
        if(active)return false;
        active=true;
        pending=requested;
        return requested;
    }
    void cancel(){pending=false;}
    boolean exit(){
        boolean play=active&&pending;
        active=pending=false;
        return play;
    }
}
