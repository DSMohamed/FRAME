// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;

namespace Frame;

static class Licensing
{
    public static readonly string Version=typeof(Program).Assembly.GetName().Version!.ToString(3);
    public static string Source=>"https://github.com/DSMohamed/FRAME/tree/v"+Version;
    public static string FFmpegRoot=>Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"FRAME","FFmpeg","9.0.2-essentials");
    public static bool Installed=>File.Exists(Media.Tool("ffmpeg"))&&File.Exists(Media.Tool("ffprobe"));
    public const string Setup="Run .\\Install-FFmpeg.ps1 from the FRAME folder in PowerShell, then reopen FRAME. See LICENSING.md for offline setup.";
    public static object Report()=>new{
        version=Version,license="MPL-2.0",copyright="Copyright (c) 2026 DSMohamed",
        source=Source,notice="LICENSING.md",licenseFile="LICENSE",legacy="MIT through v0.5.0",
        ffmpeg=new{distribution="external",package="Gyan Essentials 9.0.2",license="GPL-3.0-or-later",
            installed=Installed,installer="Install-FFmpeg.ps1",verify=".\\Install-FFmpeg.ps1 -VerifyOnly",
            upstream="https://github.com/GyanD/codexffmpeg/releases/tag/9.0.2",
            licenseFile=Path.Combine(FFmpegRoot,"LICENSE")}
    };
}

public partial class MainWindow
{
    void LicenseDialog()
    {
        Dialog("Licenses and source");
        DialogPanel.Width=480;
        DialogContent.Children.Add(Label($"FRAME {Licensing.Version}   ·   Copyright © 2026 DSMohamed",true));
        DialogContent.Children.Add(Label("FRAME source files are covered by Mozilla Public License 2.0. See LICENSE and LICENSING.md next to FRAME.exe. Releases through v0.5.0 remain available under MIT."));
        DialogContent.Children.Add(Label("Source for this release",true));
        DialogContent.Children.Add(new TextBox{Text=Licensing.Source,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            Padding=new Thickness(7),Margin=new Thickness(0,6,0,13)});
        DialogContent.Children.Add(Label("External media tools",true));
        DialogContent.Children.Add(Label("FFmpeg and ffprobe run as separate programs. Gyan Essentials 9.0.2 reports GNU GPL version 3 or later. Its LICENSE and README.txt are in the per-user FFmpeg folder."));
        DialogContent.Children.Add(new TextBox{Text=Licensing.FFmpegRoot,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            Padding=new Thickness(7),Margin=new Thickness(0,6,0,13)});
        DialogContent.Children.Add(Label("Third-party components retain their own terms. See LICENSING.md, LICENSES and MediaTools for notices."));
        DialogContent.Children.Add(ActionButton("Done",()=>DismissClick(null,null),true));
    }
}
