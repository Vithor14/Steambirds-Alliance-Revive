using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace SteambirdsVideoAnalyserStart
{
    // Starts SteambirdsLauncher.exe beside this file as the video analyser (Launcher\Program.cs), passing on any
    // arguments (--data ...).
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            var launcher = Path.Combine(folder, "SteambirdsLauncher.exe");
            if (!File.Exists(launcher))
            {
                Complain("SteambirdsLauncher.exe is not beside this program. Keep them in the same folder.",
                    "O SteambirdsLauncher.exe não está ao lado deste programa. Deixe os dois na mesma pasta.",
                    "SteambirdsLauncher.exe no está junto a este programa. Mantén los dos en la misma carpeta.",
                    "SteambirdsLauncher.exe n'est pas à côté de ce programme. Gardez les deux dans le même dossier.",
                    "SteambirdsLauncher.exe 不在本程序旁边。请把两者放在同一个文件夹中。");
                return 1;
            }

            var line = new StringBuilder("--video-analyser");
            foreach (var arg in args) line.Append(' ').Append(Quote(arg));
            try
            {
                Process.Start(new ProcessStartInfo(launcher, line.ToString()) { UseShellExecute = false, WorkingDirectory = folder });
                return 0;
            }
            catch (Exception e)
            {
                Complain("The program could not be started: " + e.Message, "O programa não pôde ser aberto: " + e.Message,
                    "No se pudo abrir el programa: " + e.Message, "Impossible d'ouvrir le programme : " + e.Message, "无法启动程序：" + e.Message);
                return 1;
            }
        }

        // In the language of Windows: the launcher, which holds the player's choice, is what failed to start.
        private static void Complain(string english, string portuguese, string spanish, string french, string chinese)
        {
            var text = english;
            switch (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
            {
                case "pt": text = portuguese; break;
                case "es": text = spanish; break;
                case "fr": text = french; break;
                case "zh": text = chinese; break;
            }
            MessageBox.Show(text, "Steambirds Video Analyser", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // The quoting Windows programs read back (CommandLineToArgvW).
        private static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var quoted = new StringBuilder("\"");
            var slashes = 0;
            foreach (var c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') quoted.Append('\\', slashes * 2 + 1).Append('"');
                else quoted.Append('\\', slashes).Append(c);
                slashes = 0;
            }
            return quoted.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
