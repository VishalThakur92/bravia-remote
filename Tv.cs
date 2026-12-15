using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BraviaRemote
{
    class Tv
    {
        public string Ip;
        public string Psk = "1234";
        public string Mac = "60:E9:AA:C1:49:21";
        public List<KeyValuePair<string, string>> AppList = new List<KeyValuePair<string, string>>();

        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        readonly Dictionary<string, string> codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Up", "AAAAAQAAAAEAAAB0Aw==" }, { "Down", "AAAAAQAAAAEAAAB1Aw==" },
            { "Left", "AAAAAQAAAAEAAAA0Aw==" }, { "Right", "AAAAAQAAAAEAAAAzAw==" },
            { "Confirm", "AAAAAQAAAAEAAABlAw==" }, { "Return", "AAAAAgAAAJcAAAAjAw==" },
            { "Home", "AAAAAQAAAAEAAABgAw==" }, { "Input", "AAAAAQAAAAEAAAAlAw==" },
            { "VolumeUp", "AAAAAQAAAAEAAAASAw==" }, { "VolumeDown", "AAAAAQAAAAEAAAATAw==" },
            { "Mute", "AAAAAQAAAAEAAAAUAw==" }, { "ChannelUp", "AAAAAQAAAAEAAAAQAw==" },
            { "ChannelDown", "AAAAAQAAAAEAAAARAw==" }, { "PlayPause", "AAAAAgAAAJcAAAAPAw==" },
            { "Rewind", "AAAAAgAAAJcAAAAbAw==" }, { "Forward", "AAAAAgAAAJcAAAAcAw==" },
            { "Stop", "AAAAAgAAAJcAAAAYAw==" }, { "ActionMenu", "AAAAAgAAAMQAAABLAw==" },
            { "PowerOff", "AAAAAQAAAAEAAAAvAw==" }, { "WakeUp", "AAAAAQAAAAEAAAAuAw==" }
        };

        static string SettingsPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BraviaRemote", "settings.txt"); }
        }

        public void LoadSettings()
        {
            if (!File.Exists(SettingsPath)) return;
            foreach (var line in File.ReadAllLines(SettingsPath))
            {
                var i = line.IndexOf('=');
                if (i < 0) continue;
                var k = line.Substring(0, i).Trim().ToLowerInvariant();
                var v = line.Substring(i + 1).Trim();
                if (k == "ip") Ip = v;
                else if (k == "psk") Psk = v;
                else if (k == "mac") Mac = v;
            }
        }

        public void SaveSettings()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllLines(SettingsPath, new[] { "ip=" + Ip, "psk=" + Psk, "mac=" + Mac });
        }

        string Post(string ip, string path, string body, string contentType, string soapAction, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create("http://" + ip + path);
            req.Method = "POST";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.ContentType = contentType;
            req.Headers["X-Auth-PSK"] = Psk;
            if (soapAction != null) req.Headers["SOAPACTION"] = soapAction;
            var bytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream()))
                return r.ReadToEnd();
        }

        static string J(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 32) sb.AppendFormat("\\u{0:x4}", (int)c);
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        object[] Call(string ip, string service, string method, string paramsJson, string version, int timeoutMs)
        {
            var body = "{\"method\":" + J(method) + ",\"id\":1,\"params\":" + paramsJson + ",\"version\":" + J(version) + "}";
            var resp = (Dictionary<string, object>)json.DeserializeObject(Post(ip, "/sony/" + service, body, "application/json", null, timeoutMs));
            if (resp.ContainsKey("error"))
            {
                var err = (object[])resp["error"];
                throw new Exception("TV error " + err[0] + ": " + (err.Length > 1 ? err[1] : ""));
            }
            return resp.ContainsKey("result") ? (object[])resp["result"] : new object[0];
        }

        object[] Call(string service, string method, string paramsJson, string version)
        {
            return Call(Ip, service, method, paramsJson, version, 4000);
        }

        bool Probe(string ip, int timeoutMs)
        {
            try { Call(ip, "system", "getPowerStatus", "[]", "1.0", timeoutMs); return true; }
            catch { return false; }
        }

        public bool Discover(Action<string> progress)
        {
            if (!string.IsNullOrEmpty(Ip) && Probe(Ip, 2500)) return true;
            progress("Searching your network");
            var prefixes = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                .Select(a => a.Address.ToString())
                .Where(a => a.StartsWith("192.168.") || a.StartsWith("10.") || a.StartsWith("172."))
                .Select(a => a.Substring(0, a.LastIndexOf('.') + 1))
                .Distinct().ToList();
            foreach (var prefix in prefixes)
            {
                var open = new List<string>();
                var tasks = Enumerable.Range(1, 254).Select(i => Task.Run(() =>
                {
                    var ip = prefix + i;
                    using (var c = new TcpClient())
                    {
                        try
                        {
                            if (c.ConnectAsync(ip, 8008).Wait(500) && c.Connected)
                                lock (open) open.Add(ip);
                        }
                        catch { }
                    }
                })).ToArray();
                Task.WaitAll(tasks);
                foreach (var ip in open)
                {
                    if (Probe(ip, 2500)) { Ip = ip; SaveSettings(); return true; }
                }
            }
            return false;
        }

        public void LoadCodes()
        {
            try
            {
                var result = Call("system", "getRemoteControllerInfo", "[]", "1.0");
                foreach (Dictionary<string, object> item in (object[])result[1])
                    codes[(string)item["name"]] = (string)item["value"];
            }
            catch { }
        }

        public void LoadApps()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (Dictionary<string, object> app in (object[])Call("appControl", "getApplicationList", "[]", "1.0")[0])
                list.Add(new KeyValuePair<string, string>(WebUtility.HtmlDecode((string)app["title"]), (string)app["uri"]));
            AppList = list.GroupBy(a => a.Key).Select(g => g.First()).OrderBy(a => a.Key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public void SendKey(string name)
        {
            string code;
            if (!codes.TryGetValue(name, out code)) throw new Exception("Unknown button: " + name);
            var body = "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:X_SendIRCC xmlns:u=\"urn:schemas-sony-com:service:IRCC:1\"><IRCCCode>"
                + code + "</IRCCCode></u:X_SendIRCC></s:Body></s:Envelope>";
            Post(Ip, "/sony/IRCC", body, "text/xml; charset=UTF-8", "\"urn:schemas-sony-com:service:IRCC:1#X_SendIRCC\"", 4000);
        }

        public string PowerStatus()
        {
            return (string)((Dictionary<string, object>)Call("system", "getPowerStatus", "[]", "1.0")[0])["status"];
        }

        public void SetPower(bool on)
        {
            Call("system", "setPowerStatus", "[{\"status\":" + (on ? "true" : "false") + "}]", "1.0");
        }

        public void WakeOnLan()
        {
            var mac = Mac.Split(':', '-').Select(h => Convert.ToByte(h, 16)).ToArray();
            var packet = new byte[102];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int i = 1; i <= 16; i++) Array.Copy(mac, 0, packet, i * 6, 6);
            using (var udp = new UdpClient())
            {
                udp.EnableBroadcast = true;
                udp.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 9));
            }
        }

        public void Volume(out int volume, out bool mute)
        {
            volume = -1; mute = false;
            foreach (Dictionary<string, object> v in (object[])Call("audio", "getVolumeInformation", "[]", "1.0")[0])
            {
                if ((string)v["target"] != "speaker") continue;
                volume = Convert.ToInt32(v["volume"]);
                mute = Convert.ToBoolean(v["mute"]);
            }
        }

        // Picture brightness (backlight on LCD models). Range comes from the TV (0-50 on the KD-43X80L).
        public bool Brightness(out int value, out int min, out int max)
        {
            value = 0; min = 0; max = 50;
            foreach (Dictionary<string, object> s in (object[])Call("video", "getPictureQualitySettings", "[{\"target\":\"brightness\"}]", "1.0")[0])
            {
                if ((string)s["target"] != "brightness") continue;
                if (s.ContainsKey("isAvailable") && !Convert.ToBoolean(s["isAvailable"])) return false;
                value = Convert.ToInt32(s["currentValue"]);
                var cand = s.ContainsKey("candidate") ? (object[])s["candidate"] : new object[0];
                if (cand.Length > 0)
                {
                    var c = (Dictionary<string, object>)cand[0];
                    if (c.ContainsKey("min")) min = Convert.ToInt32(c["min"]);
                    if (c.ContainsKey("max")) max = Convert.ToInt32(c["max"]);
                }
                return true;
            }
            return false;
        }

        public void SetBrightness(int value)
        {
            Call("video", "setPictureQualitySettings", "[{\"settings\":[{\"target\":\"brightness\",\"value\":" + J(value.ToString()) + "}]}]", "1.0");
        }

        public void LaunchApp(string uri)
        {
            Call("appControl", "setActiveApp", "[{\"uri\":" + J(uri) + ",\"data\":\"\"}]", "1.0");
        }

        public void SendText(string text)
        {
            Call("appControl", "setTextForm", "[" + J(text) + "]", "1.0");
        }

        public string AdbPath;
        string adbTarget;

        string FindAdb()
        {
            if (!string.IsNullOrEmpty(AdbPath) && File.Exists(AdbPath)) return AdbPath;
            var candidates = new List<string>
            {
                Path.Combine(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "adb.exe"),
                @"C:\Android\sdk_clean\platform-tools\adb.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk\platform-tools\adb.exe")
            };
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                if (dir.Trim().Length > 0) candidates.Add(Path.Combine(dir.Trim(), "adb.exe"));
            AdbPath = candidates.FirstOrDefault(File.Exists);
            if (AdbPath == null) throw new Exception("adb.exe not found");
            return AdbPath;
        }

        byte[] Adb(string args, int timeoutMs)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(FindAdb(), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = System.Diagnostics.Process.Start(psi))
            using (var ms = new MemoryStream())
            {
                var copy = p.StandardOutput.BaseStream.CopyToAsync(ms);
                var err = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } throw new Exception("TV did not respond to ADB"); }
                copy.Wait(2000);
                if (p.ExitCode != 0) throw new Exception(err.Result.Trim().Length > 0 ? err.Result.Trim() : "ADB error");
                return ms.ToArray();
            }
        }

        string EnsureAdb()
        {
            var target = Ip + ":5555";
            if (adbTarget != target)
            {
                var r = Encoding.UTF8.GetString(Adb("connect " + target, 8000));
                if (r.Contains("cannot") || r.Contains("failed") || r.Contains("refused"))
                    throw new Exception("Turn on Network debugging on the TV (Developer options)");
                adbTarget = target;
            }
            return target;
        }

        // Live video of the TV screen; null if ffmpeg is not installed (caller falls back to screenshots).
        public TvStream CreateStream()
        {
            var ff = TvStream.FindFfmpeg();
            if (ff == null) return null;
            return new TvStream(FindAdb(), ff, EnsureAdb());
        }

        // Grabs the TV's current screen as PNG bytes over ADB (network debugging must be on).
        public byte[] Screenshot()
        {
            var target = EnsureAdb();
            try
            {
                var png = Adb("-s " + target + " exec-out screencap -p", 15000);
                if (png.Length < 100) throw new Exception("Empty screenshot");
                return png;
            }
            catch { adbTarget = null; throw; }
        }
    }
}
