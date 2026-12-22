using System;
static class Follow {
    public static bool ExitOnSwitch(bool wasActive,bool belongsToTrial) {
        return wasActive && !belongsToTrial;
    }
    public static bool PinCapture(int row,int source,bool captured,bool sameTarget) {
        return row>=0 && source>=0 && !sameTarget && captured;
    }
    public static int Left(int x,double origin,double camera,double zoom) {
        if(!(zoom>0))throw new ArgumentOutOfRangeException("zoom");
        return checked(x-(int)Math.Round(camera+(x-origin)/zoom,MidpointRounding.AwayFromZero));
    }
}
