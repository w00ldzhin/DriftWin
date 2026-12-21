param([ValidateSet("Forms","Wpf")] [string]$Kind)
$ErrorActionPreference = 'Stop'
# Two independent UI stacks. The title reports only counters for synthetic content.
Add-Type -AssemblyName System.Windows.Forms, PresentationFramework
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class Dpi {
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
}
'@
[void][Dpi]::SetThreadDpiAwarenessContext(-4)
$lines = (1..80 | ForEach-Object { 'A sample line for selection ' + $_ }) -join "`r`n"
$count = 0
if ($Kind -eq 'Forms') {
    $form = New-Object System.Windows.Forms.Form
    $form.ClientSize = New-Object System.Drawing.Size(440,320)
    $edit = New-Object System.Windows.Forms.TextBox
    $edit.Multiline = $true
    $edit.ScrollBars = 'Vertical'
    $edit.Font = New-Object System.Drawing.Font("Consolas",14)
    $edit.Text = $lines
    $edit.Dock = 'Fill'
    $stripe = New-Object System.Windows.Forms.Panel
    $stripe.Dock = 'Top'
    $stripe.Height = 44
    $stripe.BackColor = [Drawing.Color]::FromArgb(20,170,100)
    $stripe.Add_MouseDown({
        $script:count++
        $stripe.BackColor = if ($script:count % 2) { [Drawing.Color]::FromArgb(45,90,210) } else { [Drawing.Color]::FromArgb(20,170,100) }
    })
    $form.Controls.AddRange(@($edit,$stripe))
    $form.Add_Shown({$edit.Select(0,0)})
    $timer = New-Object System.Windows.Forms.Timer
    $timer.Interval = 30
    $timer.Add_Tick({
        $first = $edit.GetCharIndexFromPosition([Drawing.Point]::new(1,1))
        $form.Text = "Forms $count $($edit.SelectionLength) $first $($edit.TextLength) $($edit.Focused)"
    })
    $timer.Start()
    [void]$form.ShowDialog()
} else {
    $form = New-Object Windows.Window
    $form.Width=410
    $form.Height=340
    $panel=New-Object Windows.Controls.DockPanel
    $stripe=New-Object Windows.Controls.Border
    $stripe.Height=44
    $stripe.Background='MediumPurple'
    $stripe.Add_MouseDown({$script:count++; $stripe.Background='Coral'})
    [Windows.Controls.DockPanel]::SetDock($stripe,'Top')
    $edit=New-Object Windows.Controls.TextBox
    $edit.Text=$lines
    $edit.FontSize=18
    $edit.AcceptsReturn=$true
    $edit.VerticalScrollBarVisibility='Visible'
    [void]$panel.Children.Add($stripe)
    [void]$panel.Children.Add($edit)
    $form.Content=$panel
    $timer=New-Object Windows.Threading.DispatcherTimer
    $timer.Interval=[TimeSpan]::FromMilliseconds(30)
    $timer.Add_Tick({
        $form.Title="Wpf $count $($edit.SelectionLength) $([int]$edit.VerticalOffset) $($edit.Text.Length) $($edit.IsKeyboardFocused)"
    })
    $timer.Start()
    [void]$form.ShowDialog()
}
