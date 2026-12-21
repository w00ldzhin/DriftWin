$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
$refs=@([Windows.Window],[Windows.Input.Mouse],[Windows.Point],[System.Xaml.XamlReader]) | ForEach-Object {$_.Assembly.Location}
Add-Type -ReferencedAssemblies $refs -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

public static class LabWpf {
    [DllImport("user32.dll")] static extern IntPtr GetCapture();
    [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr h);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out P p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p);
    struct P {public int x,y;}
    static int raw, routed, clicked, over, captured, menus, commands, dialogs, edits;
    static Window owner;
    static IntPtr Count(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled) {
        if(m==0x201) {
            raw++;
            P p; GetCursorPos(out p);
            if(WindowFromPoint(p)==h) over++;
            if(GetCapture()==h) captured++;
        }
        // Diagnostic control in this fixture only. Never capture for another process.
        if(m==0x8001) SetCapture(h);
        if(m==0x8002 && GetCapture()==h) ReleaseCapture();
        if(m==0x8004) owner.Dispatcher.BeginInvoke(new Action(delegate {
            var dialog=new Window {Owner=owner,Width=260,Height=150,Left=owner.Left+100,Top=owner.Top+120,Title="Lab confirmation"};
            var ok=new Button {Content="Accept test",Margin=new Thickness(18),Background=System.Windows.Media.Brushes.MediumPurple};
            ok.Click+=delegate {dialogs++;dialog.Close();};
            dialog.Content=ok;
            dialog.ShowDialog();
        }));
        return IntPtr.Zero;
    }
    public static void Run() {
        var win=new Window { Width=535,Height=420,Title="DriftWpf",Left=240,Top=220,WindowStartupLocation=WindowStartupLocation.Manual };
        var stack=new StackPanel {Margin=new Thickness(25)};
        owner=win;
        var btn=new Button {Content="Pulse",Height=54};
        btn.Click+=delegate {
            clicked++;
            btn.Content="Pulse   /   "+clicked;
            btn.Background=(clicked%2==1) ? System.Windows.Media.Brushes.Aquamarine : System.Windows.Media.Brushes.LightSkyBlue;
        };
        var txt=new TextBox { Height=220, AcceptsReturn=true, FontSize=18, VerticalScrollBarVisibility=ScrollBarVisibility.Visible };
        for(int i=1;i<=70;i++) txt.AppendText("Drift sample line "+i+" for selection\r\n");
        txt.Select(0,0);
        txt.ScrollToHome();
        txt.ContextMenu=new ContextMenu();
        txt.TextChanged+=delegate {edits++;};
        var item=new MenuItem {Header="Fixture command"};
        item.Click+=delegate {commands++;};
        txt.ContextMenu.Items.Add(item);
        txt.ContextMenu.Opened+=delegate {menus++;};
        stack.Children.Add(btn); stack.Children.Add(txt);
        win.Content=stack;
        win.SourceInitialized+=delegate {((HwndSource)PresentationSource.FromVisual(win)).AddHook(Count);};
        win.PreviewMouseDown+=delegate { routed++; };
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(35)};
        timer.Tick+=delegate {
            var line=txt.GetRectFromCharacterIndex(txt.SelectionStart);
            double dpi=PresentationSource.FromVisual(txt).CompositionTarget.TransformToDevice.M22;
            win.Title=String.Join(" ",new object[]{"DriftWpf",raw,routed,clicked,over,captured,txt.IsKeyboardFocused?1:0,txt.SelectionLength,(int)txt.VerticalOffset,menus,commands,dialogs,edits,(int)(line.Top*dpi),(int)(line.Bottom*dpi)});
        };
        timer.Start();
        win.ShowDialog();
    }
}
'@
[LabWpf]::Run()
