using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed class ImmersiveTunnel : IDisposable
    {
        private static readonly Regex InviteHost = new(
            @"https://[a-z0-9-]{1,63}\.trycloudflare\.com\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private readonly object gate = new();
        private Process process;
        private Uri address;
        private bool registered;
        internal volatile bool RateLimited;
        internal bool Running => process != null && !process.HasExited;

        internal Uri ReadyAddress
        {
            get
            {
                lock (gate) return registered ? address : null;
            }
        }

        internal void Start(string localOrigin)
        {
            var info = new ProcessStartInfo
            {
                FileName = Executable(),
                Arguments = "tunnel --no-autoupdate --protocol http2 --url " + localOrigin,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            process = new Process { StartInfo = info };
            process.OutputDataReceived += Read;
            process.ErrorDataReceived += Read;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        private void Read(object sender, DataReceivedEventArgs evt)
        {
            if (string.IsNullOrEmpty(evt.Data)) return;
            if (evt.Data.IndexOf("status 429", StringComparison.OrdinalIgnoreCase) >= 0) RateLimited = true;
            var url = InviteHost.Match(evt.Data);
            lock (gate)
            {
                if (url.Success) address = new Uri(url.Value);
                if (evt.Data.IndexOf("Registered tunnel connection", StringComparison.OrdinalIgnoreCase) >= 0)
                    registered = true;
            }
        }

        private static string Executable()
        {
            bool windows = Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
            string name = windows ? "cloudflared.exe" : "cloudflared";
            string appDirectory = Path.GetDirectoryName(Application.dataPath);
            var paths = windows
                ? new[] { Path.Combine(appDirectory, name), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "cloudflared", name),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "cloudflared", name) }
                : new[] { Path.Combine(appDirectory, name), "/opt/homebrew/bin/cloudflared", "/usr/local/bin/cloudflared" };
            foreach (string path in paths)
                if (File.Exists(path)) return path;
            return name;
        }

        public void Dispose()
        {
            if (process == null) return;
            process.OutputDataReceived -= Read;
            process.ErrorDataReceived -= Read;
            try
            {
                if (!process.HasExited) process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            process.Dispose();
            process = null;
        }
    }
}
