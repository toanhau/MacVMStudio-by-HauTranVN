// v2.3.1: gõ phím vào máy ảo qua QMP (cổng điều khiển QEMU, file qmp.sock trong thư mục VM).
// Dùng cho bước cài Offline: Terminal trong macOS Recovery hay mất chữ khi gõ qua cửa sổ VM
// (nhất là khi bật Unikey/EVKey) và không dán được từ Windows. Phím gửi qua QMP đi thẳng vào
// bàn phím USB ảo của QEMU, không qua bộ gõ của Windows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MacVMStudio
{
    // .NET Framework không có UnixDomainSocketEndPoint; Windows 10 1803+ hỗ trợ AF_UNIX.
    internal sealed class UnixSocketEndPoint : EndPoint
    {
        private readonly string _path;
        public UnixSocketEndPoint(string path) { _path = path; }
        public override AddressFamily AddressFamily { get { return AddressFamily.Unix; } }
        public override SocketAddress Serialize()
        {
            byte[] p = Encoding.UTF8.GetBytes(_path);
            var sa = new SocketAddress(AddressFamily.Unix, 2 + p.Length + 1);
            for (int i = 0; i < p.Length; i++) sa[2 + i] = p[i];
            sa[2 + p.Length] = 0;
            return sa;
        }
        public override EndPoint Create(SocketAddress socketAddress) { return this; }
        public override string ToString() { return _path; }
    }

    internal static class QmpTyper
    {
        // v2.3.1: script cai Offline nam san trong dia CD-ROM macvm-tools-clipboard.iso (volume MACVM_SETUP)
        // duoc app tu gan vao moi VM khi Start. Chi can go 1 dong ngan (~4 giay) thay vi 1278 ky tu (~2.5 phut),
        // uu tien pkgutil --expand-full de khop 100% build voi InstallAssistant.pkg, tranh loi relocatable="/".
        public const string OfflineInstallCommand = "sh /Volumes/MACVM_SETUP/install-offline.sh";
        public const string OfflineInstallScript = OfflineInstallCommand;

        private static readonly Dictionary<char, string> Plain = new Dictionary<char, string>
        {
            {' ', "spc"}, {'/', "slash"}, {'.', "dot"}, {'-', "minus"}, {',', "comma"},
            {'=', "equal"}, {'\'', "apostrophe"}, {';', "semicolon"}, {'\\', "backslash"},
            {'[', "bracket_left"}, {']', "bracket_right"}, {'`', "grave_accent"},
            {'1', "1"}, {'2', "2"}, {'3', "3"}, {'4', "4"}, {'5', "5"},
            {'6', "6"}, {'7', "7"}, {'8', "8"}, {'9', "9"}, {'0', "0"},
        };
        private static readonly Dictionary<char, string> Shifted = new Dictionary<char, string>
        {
            {'_', "minus"}, {'"', "apostrophe"}, {':', "semicolon"}, {'~', "grave_accent"},
            {'<', "comma"}, {'>', "dot"}, {'?', "slash"}, {'+', "equal"}, {'|', "backslash"},
            {'!', "1"}, {'@', "2"}, {'#', "3"}, {'$', "4"}, {'%', "5"}, {'^', "6"}, {'&', "7"},
            {'*', "8"}, {'(', "9"}, {')', "0"}, {'{', "bracket_left"}, {'}', "bracket_right"},
        };

        /// <summary>Gõ <paramref name="text"/> rồi Enter vào VM. Trả về null nếu thành công, ngược lại là lý do lỗi (tiếng Việt).</summary>
        public static string TypeLine(string vmDir, string vmName, string text, bool clearLineFirst)
        {
            string sock = VmPaths.QmpSocketPath(vmDir, vmName);
            if (!File.Exists(sock))
                return "Không thấy " + sock + " — máy ảo chưa chạy (bấm ▶ Khởi động trước).";
            text = text.Replace("\r", "");
            foreach (char c in text)
                if (c != '\n' && !IsTypable(c)) return "Ký tự '" + c + "' không gõ được qua QMP.";

            Socket s = null;
            Exception last = null;
            for (int attempt = 0; attempt < 5 && s == null; attempt++)
            {
                try
                {
                    var t = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                    t.Connect(new UnixSocketEndPoint(sock));
                    s = t;
                }
                catch (Exception ex) { last = ex; Thread.Sleep(600); }
            }
            if (s == null)
                return "Không kết nối được cổng QMP của máy ảo (" + (last == null ? "?" : last.Message) + "). Có thể reims-ctl đang dùng cổng này, thử lại sau vài giây.";

            try
            {
                s.ReceiveTimeout = 5000;
                s.SendTimeout = 5000;
                var reader = new QmpReader(s);
                string greet = reader.ReadMessage();
                if (greet == null || greet.IndexOf("\"QMP\"", StringComparison.Ordinal) < 0)
                    return "Cổng QMP không trả lời đúng (không phải QEMU?).";
                string err = Exec(s, reader, "{\"execute\":\"qmp_capabilities\"}");
                if (err != null) return err;

                if (clearLineFirst)
                {
                    // Ctrl+C: hủy lần gõ trước còn kẹt (ví dụ heredoc chưa đóng vì mất chữ "EOF").
                    err = Key(s, reader, "ctrl", "c");
                    if (err != null) return err;
                    Thread.Sleep(400);
                    // Ctrl+U: xóa chữ đang gõ dở trên dòng lệnh (bash/zsh), tránh dính chữ rác.
                    err = Key(s, reader, "ctrl", "u");
                    if (err != null) return err;
                }
                foreach (char c in text)
                {
                    // Xuống dòng = Enter; nghỉ thêm để bash in dấu nhắc "> " của heredoc.
                    if (c == '\n') { err = Key(s, reader, null, "ret"); if (err != null) return err; Thread.Sleep(150); continue; }
                    string qcode; bool shift;
                    Map(c, out qcode, out shift);
                    err = shift ? Key(s, reader, "shift", qcode) : Key(s, reader, null, qcode);
                    if (err != null) return err;
                }
                return Key(s, reader, null, "ret");
            }
            catch (Exception ex)
            {
                return "Lỗi khi gửi phím qua QMP: " + ex.Message;
            }
            finally
            {
                try { s.Shutdown(SocketShutdown.Both); } catch { }
                try { s.Close(); } catch { }
            }
        }

        private static bool IsTypable(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || Plain.ContainsKey(c) || Shifted.ContainsKey(c);
        }

        private static void Map(char c, out string qcode, out bool shift)
        {
            if (c >= 'a' && c <= 'z') { qcode = c.ToString(); shift = false; return; }
            if (c >= 'A' && c <= 'Z') { qcode = char.ToLowerInvariant(c).ToString(); shift = true; return; }
            if (Plain.TryGetValue(c, out qcode)) { shift = false; return; }
            qcode = Shifted[c]; shift = true;
        }

        // Nhấn giữ modifier (nếu có), nhấn rồi nhả phím, nhả modifier. Có nghỉ giữa các bước để
        // macOS không bỏ sót phím (gõ quá nhanh qua bàn phím USB ảo dễ mất chữ).
        private static string Key(Socket s, QmpReader r, string modifier, string qcode)
        {
            string err;
            if (modifier != null) { err = Ev(s, r, modifier, true); if (err != null) return err; Thread.Sleep(30); }
            err = Ev(s, r, qcode, true); if (err != null) return err;
            Thread.Sleep(35);
            err = Ev(s, r, qcode, false); if (err != null) return err;
            if (modifier != null) { Thread.Sleep(30); err = Ev(s, r, modifier, false); if (err != null) return err; }
            Thread.Sleep(45);
            return null;
        }

        private static string Ev(Socket s, QmpReader r, string qcode, bool down)
        {
            return Exec(s, r, "{\"execute\":\"input-send-event\",\"arguments\":{\"events\":[{\"type\":\"key\",\"data\":{\"down\":" +
                (down ? "true" : "false") + ",\"key\":{\"type\":\"qcode\",\"data\":\"" + qcode + "\"}}}]}}");
        }

        private static string Exec(Socket s, QmpReader r, string json)
        {
            byte[] b = Encoding.UTF8.GetBytes(json + "\n");
            s.Send(b);
            while (true)
            {
                string msg = r.ReadMessage();
                if (msg == null) return "QEMU đóng kết nối QMP.";
                if (msg.IndexOf("\"event\"", StringComparison.Ordinal) >= 0 && msg.IndexOf("\"return\"", StringComparison.Ordinal) < 0) continue; // bỏ qua event
                if (msg.IndexOf("\"error\"", StringComparison.Ordinal) >= 0) return "QEMU báo lỗi: " + msg;
                return null;
            }
        }

        private sealed class QmpReader
        {
            private readonly Socket _s;
            private readonly StringBuilder _buf = new StringBuilder();
            private readonly byte[] _tmp = new byte[4096];
            public QmpReader(Socket s) { _s = s; }
            // QMP gửi mỗi thông điệp JSON trên một dòng.
            public string ReadMessage()
            {
                while (true)
                {
                    string all = _buf.ToString();
                    int nl = all.IndexOf('\n');
                    if (nl >= 0)
                    {
                        _buf.Remove(0, nl + 1);
                        string line = all.Substring(0, nl).Trim();
                        if (line.Length == 0) continue;
                        return line;
                    }
                    int n = _s.Receive(_tmp);
                    if (n <= 0) return null;
                    _buf.Append(Encoding.UTF8.GetString(_tmp, 0, n));
                }
            }
        }
    }
}
