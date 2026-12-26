// SPDX-License-Identifier: MPL-2.0
using System.Windows;
namespace Frame;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        try
        {
            Storage.Init();
#if DEBUG
            if(args.Contains("--make-example")){Example.Create();return 0;}
#endif
            if(args.Contains("--mcp")) return Mcp.Run().GetAwaiter().GetResult();
            using var mutex=new Mutex(true,Bridge.Pipe+"-window",out bool owned);
            if(!owned)
            {
                Bridge.Send("{\"name\":\"focus\"}").GetAwaiter().GetResult();
                return 0;
            }
            // Exit before creating a window. Its close handler clears recovery.
            if(!Licensing.Installed)
            {
                MessageBox.Show(Licensing.Setup,"Missing media tools");
                return 1;
            }
            var app=new Application();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Theme.xaml",UriKind.Relative)});
            var win=new MainWindow(args);
            return app.Run(win);
        }
        catch(Exception ex)
        {
            try{File.AppendAllText(Path.Combine(Storage.Root,"errors.log"),DateTime.Now+" "+ex+Environment.NewLine);}catch{}
            if(!args.Any(x=>x.StartsWith("--")))MessageBox.Show(ex.Message,"FRAME",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
}
