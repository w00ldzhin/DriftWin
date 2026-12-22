using System;
static class Follow {
    public static int Left(int x,double origin,double camera,double zoom) {
        if(!(zoom>0))throw new ArgumentOutOfRangeException("zoom");
        return checked(x-(int)Math.Round(camera+(x-origin)/zoom,MidpointRounding.AwayFromZero));
    }
}
