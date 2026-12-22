using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class RangeProbe {
    [StructLayout(LayoutKind.Sequential)] struct Device {
        public ushort page,usage;
        public uint flags;
        public IntPtr target;
    }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] list,uint count,int size);
    [DllImport("user32.dll")] static extern bool RegisterPointerDeviceNotifications(IntPtr h,bool range);
    public int Arrive,Leave,RawA,RawB,Armed,Successful,Timeouts,ClicksWhileClosed;
    public bool Closed;
    int until;
    public Action<bool> SetOpen;
    public void Start(IntPtr h){
        var dev=new Device{page=0x0d,usage=5,flags=0x100,target=h};
        var devices=SetMouse ? new[]{dev,new Device{page=1,usage=2,flags=0x100,target=h}}:new[]{dev};
        Program.Log("range="+RegisterPointerDeviceNotifications(h,true)+" raw="+
            RegisterRawInputDevices(devices,(uint)devices.Length,Marshal.SizeOf(dev)));
    }
    public bool SetMouse;
    public void Receive(int msg,int zone){
        if(msg==0xff){if(zone==1)RawA++;if(zone==2)RawB++;}
        if(msg==0x201 && Closed)ClicksWhileClosed++;
        if(msg==0x23a)Leave++;
        if(msg!=0x239)return;
        Arrive++;
        if(zone!=2 || Closed || Control.MouseButtons!=MouseButtons.None)return;
        Armed++;
        until=unchecked(Environment.TickCount+350);
        Closed=true;
        SetOpen(false);
    }
    public void Tick(){
        if(Closed && unchecked(Environment.TickCount-until)>=0)Open(false);
    }
    public void Open(bool received){
        if(!Closed)return;
        Closed=false;
        if(received)Successful++;else Timeouts++;
        SetOpen(true);
    }
    public string Summary(){
        return String.Format("proximity in={0} out={1} rawA={2} rawB={3} closed={4} reopenedOnPTP={5} timeouts={6} intercepted={7}",
            Arrive,Leave,RawA,RawB,Armed,Successful,Timeouts,ClicksWhileClosed);
    }
}
