using System;
using System.Reflection;
using System.Windows;

[assembly: AssemblyTitle("Arctic hood Desktop")]
[assembly: AssemblyDescription("Arctic hood Music Player")]
[assembly: AssemblyProduct("Arctic hood")]
[assembly: AssemblyCompany("Arctic hood Desktop")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Sonora
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application app = new Application();
            MainWindow window = new MainWindow(args);
            app.MainWindow = window;
            app.Run(window);
        }
    }
}
