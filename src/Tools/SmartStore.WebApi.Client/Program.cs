using System;
#if WINDOWS
using System.Windows.Forms;
#endif

namespace SmartStore.WebApi.Client
{
    static class Program
    {
        public static string AppName => "SmartStore Web API Client v.1.8";
        public static string ConsumerName => "My shopping data consumer v.1.8";

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--smoke")
            {
                if (args.Length != 4)
                {
                    Console.Error.WriteLine(SmokeTest.Usage);
                    return 2;
                }

                return SmokeTest.Run(args[1], args[2], args[3], Console.Out);
            }

#if WINDOWS
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
#else
            // Without Windows Forms only the smoke test is available.
            Console.Error.WriteLine(SmokeTest.Usage);
            return 2;
#endif
        }
    }
}
