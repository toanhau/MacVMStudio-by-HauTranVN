// ClipBridge: clipboard 2 chieu Windows <-> macOS VM cho chu, anh va FILE/THU MUC.
// Copy ben nay (Ctrl+C / Cmd+C) la dan duoc ben kia (Cmd+V / Ctrl+V), khong can mo trang web.
// Phia Mac la agent JXA (osascript) chay nen bang LaunchAgent, hoi /c2/state moi 0.5 giay.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public static class ClipBridge
{
    public static Action<string> Log = s => { };
    public static Action<string, string> LogBilingual;
    public static int Port = 18765;
    public static long MaxFilesBytes = 4L << 30; // v2.3.1: 4 GB moi lan copy (truoc: 16 GB, de day o %TEMP%); lon hon thi dung C:\MacVM-Share

    static void EmitLog(string vi, string en)
    {
        if (LogBilingual != null) LogBilingual(vi, en);
        else if (Log != null) Log(vi);
    }

    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();

    static readonly string Cache = Path.Combine(Path.GetTempPath(), "MacVMClip");
    static readonly object Lk = new object();
    // v2.3.1: zipping has its own lock, so /c2/state (and the Mac agent) never waits behind a big zip
    static readonly object ZipLk = new object();
    static uint _ownSeq = 0xFFFFFFFF;   // seq do chinh minh dat tu Mac -> Mac bo qua
    static uint _kindSeq = 0xFFFFFFFF; static string _kind = "none";
    static uint _zipSeq = 0xFFFFFFFF; static string _zipPath;
    public static DateTime LastClipboardPollUtc { get; private set; }

    static T Sta<T>(Func<T> f)
    {
        T r = default(T); Exception err = null;
        var t = new Thread(() => { try { r = f(); } catch (Exception e) { err = e; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        if (err != null) throw err;
        return r;
    }

    // v2.3.1 (B1): chi nhan request tu macOS (curl, Host 10.0.2.2) hoac trang Drop cung goc;
    // tu choi trang web la tren trinh duyet Windows (Origin/Sec-Fetch-Site khac) va DNS rebinding (Host la).
    public static bool IsTrustedRequest(HttpListenerRequest req, int port)
    {
        string host = (req.Headers["Host"] ?? "").Trim().ToLowerInvariant();
        string sp = ":" + port;
        if (host != "10.0.2.2" + sp && host != "127.0.0.1" + sp && host != "localhost" + sp) return false;
        string origin = req.Headers["Origin"];
        if (!string.IsNullOrEmpty(origin))
        {
            string o = origin.Trim().TrimEnd('/').ToLowerInvariant();
            if (o != "http://10.0.2.2" + sp && o != "http://127.0.0.1" + sp && o != "http://localhost" + sp) return false;
        }
        string site = req.Headers["Sec-Fetch-Site"];
        if (!string.IsNullOrEmpty(site) && site != "same-origin" && site != "none") return false;
        return true;
    }

    // Tra ve true neu da xu ly request
    public static bool Handle(HttpListenerContext ctx)
    {
        string p = ctx.Request.Url.AbsolutePath, m = ctx.Request.HttpMethod;
        var res = ctx.Response;
        if (p == "/agent.js") { Send(res, AgentJs(), "text/plain; charset=utf-8"); return true; }
        if (!p.StartsWith("/c2/")) return false;
        try
        {
            switch (p)
            {
                case "/c2/state":
                    Send(res, State(), "text/plain");
                    LastClipboardPollUtc = DateTime.UtcNow;
                    break;
                case "/c2/text":
                    if (m == "GET") Send(res, Sta(() => Clipboard.ContainsText() ? Clipboard.GetText() : "").Replace("\r\n", "\n"), "text/plain; charset=utf-8");
                    else { string t; using (var r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) t = r.ReadToEnd(); SetText(t); Send(res, "ok", "text/plain"); }
                    break;
                case "/c2/image":
                    if (m == "GET") SendBytes(res, GetImagePng(), "image/png");
                    else { var ms = new MemoryStream(); ctx.Request.InputStream.CopyTo(ms); SetImage(ms.ToArray()); Send(res, "ok", "text/plain"); }
                    break;
                case "/c2/files": SendFilesZip(res); break;
                case "/c2/put": PutFiles(ctx); Send(res, "ok", "text/plain"); break;
                default: res.StatusCode = 404; res.Close(); break;
            }
        }
        catch (Exception e)
        {
            EmitLog("[Clipboard] Lỗi: " + e.Message, "[Clipboard] Error: " + e.Message);
            try { res.StatusCode = 500; Send(res, e.Message, "text/plain"); } catch { }
        }
        return true;
    }

    // "seq kind": kind = text | image | files | mac | none
    static string State()
    {
        uint seq = GetClipboardSequenceNumber();
        lock (Lk)
        {
            if (seq == _ownSeq) return seq + " mac";
            if (seq != _kindSeq)
            {
                _kind = Sta(() =>
                {
                    if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Count > 0) return "files";
                    if (Clipboard.ContainsText()) return "text";
                    if (Clipboard.ContainsImage()) return "image";
                    return "none";
                });
                _kindSeq = seq;
            }
            return seq + " " + _kind;
        }
    }

    static void MarkOwn() { lock (Lk) { _ownSeq = GetClipboardSequenceNumber(); } }

    static void SetText(string t)
    {
        if (string.IsNullOrEmpty(t)) return;
        t = t.Replace("\r\n", "\n").Replace("\n", "\r\n");
        Sta(() => { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, t), true, 10, 100); return 0; });
        MarkOwn();
        EmitLog("[Clipboard] Mac -> Windows: chữ (" + t.Length + " ký tự)",
                "[Clipboard] Mac -> Windows: text (" + t.Length + " chars)");
    }

    static byte[] GetImagePng()
    {
        return Sta(() =>
        {
            var d = Clipboard.GetDataObject();
            if (d != null && d.GetDataPresent("PNG")) { var s = d.GetData("PNG") as MemoryStream; if (s != null) return s.ToArray(); }
            var img = Clipboard.GetImage();
            if (img == null) return new byte[0];
            using (var ms = new MemoryStream()) { img.Save(ms, ImageFormat.Png); return ms.ToArray(); }
        });
    }

    static void SetImage(byte[] png)
    {
        Sta(() =>
        {
            using (var src = Image.FromStream(new MemoryStream(png)))
            {
                var bmp = new Bitmap(src);
                var d = new DataObject();
                d.SetData(DataFormats.Bitmap, true, bmp);
                d.SetData("PNG", false, new MemoryStream(png));
                Clipboard.SetDataObject(d, true, 10, 100);
            }
            return 0;
        });
        MarkOwn();
        EmitLog("[Clipboard] Mac -> Windows: ảnh (" + png.Length / 1024 + " KB)",
                "[Clipboard] Mac -> Windows: image (" + png.Length / 1024 + " KB)");
    }

    // Windows -> Mac: dong goi file/thu muc dang copy thanh zip (khong nen) roi gui
    static void SendFilesZip(HttpListenerResponse res)
    {
        uint seq = GetClipboardSequenceNumber();
        string zip;
        lock (ZipLk)
        {
            if (seq != _zipSeq || _zipPath == null || !File.Exists(_zipPath))
            {
                var list = Sta(() => Clipboard.ContainsFileDropList() ? Clipboard.GetFileDropList().Cast<string>().ToList() : new List<string>());
                if (list.Count == 0) throw new Exception("Windows clipboard has no files");
                long total = 0;
                foreach (var f in list)
                    total += File.Exists(f) ? new FileInfo(f).Length
                           : Directory.Exists(f) ? new DirectoryInfo(f).EnumerateFiles("*", SearchOption.AllDirectories).Sum(x => x.Length) : 0;
                if (total > MaxFilesBytes) throw new Exception("Selection too large (" + (total >> 30) + " GB), use C:\\MacVM-Share");
                Directory.CreateDirectory(Cache);
                foreach (var old in Directory.GetFiles(Cache, "w*.zip")) try { File.Delete(old); } catch { }
                zip = Path.Combine(Cache, "w" + seq + ".zip");
                using (var fs = File.Create(zip))
                using (var za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    foreach (var f in list)
                    {
                        if (File.Exists(f)) za.CreateEntryFromFile(f, Path.GetFileName(f), CompressionLevel.NoCompression);
                        else if (Directory.Exists(f)) AddDir(za, f, new DirectoryInfo(f).Name);
                    }
                }
                _zipSeq = seq; _zipPath = zip;
                EmitLog("[Clipboard] Windows -> Mac: " + list.Count + " mục (" + (total >> 20) + " MB)",
                        "[Clipboard] Windows -> Mac: " + list.Count + " item(s) (" + (total >> 20) + " MB)");
            }
            zip = _zipPath;
        }
        res.ContentType = "application/zip";
        using (var fs = File.OpenRead(zip)) { res.ContentLength64 = fs.Length; fs.CopyTo(res.OutputStream, 1 << 20); }
        res.Close();
    }

    static void AddDir(ZipArchive za, string dir, string rel)
    {
        bool empty = true;
        foreach (var f in Directory.GetFiles(dir)) { za.CreateEntryFromFile(f, rel + "/" + Path.GetFileName(f), CompressionLevel.NoCompression); empty = false; }
        foreach (var d in Directory.GetDirectories(dir)) { AddDir(za, d, rel + "/" + Path.GetFileName(d)); empty = false; }
        if (empty) za.CreateEntry(rel + "/");
    }

    // Mac -> Windows: moi muc Mac copy la 1 zip (ditto), mo ra vao thu muc tam roi dat vao clipboard
    static void PutFiles(HttpListenerContext ctx)
    {
        var q = ctx.Request.QueryString;
        string b = new string((q["b"] ?? "0").Where(char.IsLetterOrDigit).ToArray());
        int i = int.Parse(q["i"] ?? "0"), n = int.Parse(q["n"] ?? "1");
        bool isDir = (q["d"] ?? "1") != "0";
        string dest = Path.Combine(Cache, "m" + b);
        if (i == 0)
        {
            Directory.CreateDirectory(Cache);
            foreach (var old in Directory.GetDirectories(Cache, "m*"))
                try { if (Directory.GetCreationTime(old) < DateTime.Now.AddHours(-12)) Directory.Delete(old, true); } catch { }
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
        }
        Directory.CreateDirectory(dest);
        string tmp = Path.Combine(Cache, "up" + b + "_" + i + ".zip");
        using (var fs = File.Create(tmp)) ctx.Request.InputStream.CopyTo(fs, 1 << 20);
        string root = Path.GetFullPath(dest) + Path.DirectorySeparatorChar;
        using (var za = new ZipArchive(File.OpenRead(tmp), ZipArchiveMode.Read, false, Encoding.UTF8))
        {
            foreach (var e in za.Entries)
            {
                string name = e.FullName.Normalize(NormalizationForm.FormC).Replace('\\', '/');
                if (name.StartsWith("__MACOSX/") || Path.GetFileName(name.TrimEnd('/')).StartsWith("._")) continue;
                if (name.EndsWith("/"))
                {
                    if (!isDir) continue;
                    string dirFull = Path.GetFullPath(Path.Combine(dest, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (dirFull.StartsWith(root, StringComparison.OrdinalIgnoreCase)) Directory.CreateDirectory(dirFull);
                    continue;
                }
                string relOut = isDir ? name : Path.GetFileName(name);
                if (string.IsNullOrEmpty(relOut)) continue;
                string full = Path.GetFullPath(Path.Combine(dest, relOut.Replace('/', Path.DirectorySeparatorChar)));
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // chan ../
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                e.ExtractToFile(full, true);
            }
        }
        File.Delete(tmp);
        if (i < n - 1) return;
        var items = new StringCollection();
        foreach (var e in Directory.GetFileSystemEntries(dest)) items.Add(e);
        Sta(() =>
        {
            var dobj = new DataObject();
            dobj.SetFileDropList(items);
            // Neu copy dung 1 file anh (<= 20 MB), gan them Bitmap/PNG de Ctrl+V dan truc tiep vao chat/Paint/trinh duyet lan Explorer
            if (items.Count == 1 && File.Exists(items[0]))
            {
                string ext = Path.GetExtension(items[0]).ToLowerInvariant();
                if ((ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif") && new FileInfo(items[0]).Length <= (20L << 20))
                {
                    try
                    {
                        byte[] raw = File.ReadAllBytes(items[0]);
                        using (var src = Image.FromStream(new MemoryStream(raw)))
                        {
                            dobj.SetData(DataFormats.Bitmap, true, new Bitmap(src));
                            if (ext == ".png") dobj.SetData("PNG", false, new MemoryStream(raw));
                            else
                            {
                                using (var pms = new MemoryStream())
                                {
                                    src.Save(pms, ImageFormat.Png);
                                    dobj.SetData("PNG", false, new MemoryStream(pms.ToArray()));
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            Clipboard.SetDataObject(dobj, true, 10, 100);
            return 0;
        });
        MarkOwn();
        string names = string.Join(", ", items.Cast<string>().Select(Path.GetFileName));
        EmitLog("[Clipboard] Mac -> Windows: " + items.Count + " mục (" + names + "), bấm Ctrl+V để dán",
                "[Clipboard] Mac -> Windows: " + items.Count + " item(s) (" + names + "), press Ctrl+V to paste");
    }

    static void Send(HttpListenerResponse res, string s, string type) { SendBytes(res, Encoding.UTF8.GetBytes(s), type); }
    static void SendBytes(HttpListenerResponse res, byte[] b, string type)
    {
        res.ContentType = type; res.ContentLength64 = b.Length;
        res.OutputStream.Write(b, 0, b.Length); res.Close();
    }

    // Cai agent ben Mac: chay 1 lan, tu khoi dong lai moi lan dang nhap
    public static string AgentSh()
    {
        return "#!/bin/sh\n" +
"# MacVM ClipBridge: copy/paste chu, anh, file 2 chieu voi Windows\n" +
"S=http://10.0.2.2:" + Port + "\n" +
"D=\"$HOME/Library/Application Support/MacVMClip\"\n" +
"P=\"$HOME/Library/LaunchAgents/com.macvm.clipbridge.plist\"\n" +
"L=gui/$(id -u)/com.macvm.clipbridge\n" +
"launchctl bootout $L 2>/dev/null\n" +
"if [ \"$1\" = uninstall ]; then rm -rf \"$D\" \"$P\"; echo 'Da go ClipBridge'; exit 0; fi\n" +
"mkdir -p \"$D\" \"$HOME/Library/LaunchAgents\"\n" +
"curl -fsS $S/agent.js -o \"$D/agent.js\" || { echo 'Khong ket noi duoc MacVM Studio tren Windows'; exit 1; }\n" +
"cat > \"$P\" <<EOF\n" +
"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
"<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
"<plist version=\"1.0\"><dict>\n" +
"<key>Label</key><string>com.macvm.clipbridge</string>\n" +
"<key>ProgramArguments</key><array><string>/usr/bin/osascript</string><string>-l</string><string>JavaScript</string><string>$D/agent.js</string></array>\n" +
"<key>RunAtLoad</key><true/><key>KeepAlive</key><true/>\n" +
"<key>StandardErrorPath</key><string>$HOME/Library/Logs/MacVMClip.log</string>\n" +
"</dict></plist>\n" +
"EOF\n" +
"launchctl bootstrap gui/$(id -u) \"$P\" && echo 'Xong! ClipBridge chay nen, tu bat moi lan dang nhap. Co the dong Terminal.'\n";
    }

    public static string AgentJs()
    {
        return @"ObjC.import('AppKit');
const app = Application.currentApplication(); app.includeStandardAdditions = true;
const S = 'http://10.0.2.2:" + Port + @"';
const pb = $.NSPasteboard.generalPasteboard;
const fm = $.NSFileManager.defaultManager;
const base = $.NSHomeDirectory().js + '/Library/Caches/MacVMClip';
function q(s) { return ""'"" + s.replace(/'/g, ""'\\''"") + ""'""; }
function sh(c) { return app.doShellScript(c); }
function getData(p) { const d = $.NSData.dataWithContentsOfURL($.NSURL.URLWithString(S + p)); return d.isNil() ? null : d; }
function getStr(p) { const d = getData(p); return d ? $.NSString.alloc.initWithDataEncoding(d, $.NSUTF8StringEncoding).js : null; }
function note(t) { try { app.displayNotification(t, { withTitle: 'MacVM Clipboard' }); } catch (e) {} }
sh('mkdir -p ' + q(base) + ' && find ' + q(base) + ' -mindepth 1 -maxdepth 1 -mmin +720 -exec rm -rf {} +');

let seen = pb.changeCount, mine = -1, winSeq = null;
const st0 = getStr('/c2/state'); if (st0) winSeq = st0.split(' ')[0];

function types() { return ObjC.deepUnwrap(pb.types) || []; }

function pushMac() {
  const urls = [];
  const objects = pb.readObjectsForClassesOptions($([$.NSURL]), $({NSPasteboardURLReadingFileURLsOnlyKey: true}));
  if (!objects.isNil()) {
    for (let i = 0; i < objects.count; ++i) {
      const url = objects.objectAtIndex(i);
      if (url.isFileURL) urls.push(url.path.js);
    }
  }
  
  if (urls.length) {
    const b = String(Date.now()), dir = base + '/up' + b;
    sh('mkdir -p ' + q(dir));
    urls.forEach((p, i) => {
      const z = dir + '/' + i + '.zip';
      const st = dir + '/s' + i;
      const isDir = sh('[ -d ' + q(p) + ' ] && echo 1 || echo 0').trim() === '1';
      if (isDir) {
        sh('ditto -c -k --norsrc --keepParent ' + q(p) + ' ' + q(z) + ' && curl -fsS -m 0 -T ' + q(z) + ' ' + q(S + '/c2/put?b=' + b + '&i=' + i + '&n=' + urls.length + '&d=1') + ' && rm -f ' + q(z));
      } else {
        sh('mkdir -p ' + q(st) + ' && (cp -c ' + q(p) + ' ' + q(st) + '/ 2>/dev/null || ln ' + q(p) + ' ' + q(st) + '/ 2>/dev/null || cp -p ' + q(p) + ' ' + q(st) + '/) && ditto -c -k --norsrc ' + q(st) + ' ' + q(z) + ' && curl -fsS -m 0 -T ' + q(z) + ' ' + q(S + '/c2/put?b=' + b + '&i=' + i + '&n=' + urls.length + '&d=0') + ' && rm -rf ' + q(st) + ' ' + q(z));
      }
    });
    sh('rm -rf ' + q(dir));
    return;
  }
  const str = pb.stringForType($.NSPasteboardTypeString);
  if (!str.isNil()) {
    const f = base + '/t.txt';
    str.writeToFileAtomicallyEncodingError(f, true, $.NSUTF8StringEncoding, null);
    sh('curl -fsS -m 10 -X POST --data-binary @' + q(f) + ' ' + q(S + '/c2/text') + ' && rm -f ' + q(f));
    return;
  }
  let img = pb.dataForType('public.png');
  if (img.isNil()) { const t = pb.dataForType('public.tiff'); if (!t.isNil()) img = $.NSBitmapImageRep.imageRepWithData(t).representationUsingTypeProperties(4, $({})); }
  if (img && !img.isNil()) {
    const f = base + '/i.png';
    img.writeToFileAtomically(f, true);
    sh('curl -fsS -m 30 -X POST --data-binary @' + q(f) + ' ' + q(S + '/c2/image') + ' && rm -f ' + q(f));
  }
}

function pullWin(kind, seq) {
  if (kind === 'text') {
    const t = getStr('/c2/text'); if (t === null || t === '') return;
    pb.clearContents; pb.setStringForType($(t), $.NSPasteboardTypeString);
  } else if (kind === 'image') {
    const d = getData('/c2/image'); if (!d || d.length == 0) return;
    pb.clearContents; pb.setDataForType(d, 'public.png');
    const im = $.NSImage.alloc.initWithData(d); if (!im.isNil()) pb.setDataForType(im.TIFFRepresentation, 'public.tiff');
  } else if (kind === 'files') {
    const dir = base + '/w' + seq;
    try { sh('rm -rf ' + q(dir) + ' && mkdir -p ' + q(dir) + ' && curl -fsS -m 0 -o ' + q(dir + '/.z') + ' ' + q(S + '/c2/files') + ' && ditto -x -k ' + q(dir + '/.z') + ' ' + q(dir) + ' && rm -f ' + q(dir + '/.z')); }
    catch (e) { throw e; }
    const names = ObjC.deepUnwrap(fm.contentsOfDirectoryAtPathError(dir, null)) || [];
    const urls = names.filter(n => n !== '.z').map(n => $.NSURL.fileURLWithPath(dir + '/' + n));
    if (!urls.length) return;
    if (pb.changeCount !== seen) return;
    pb.clearContents; if (!pb.writeObjects($(urls))) throw Error('Finder pasteboard write failed');
    note('Da san sang ' + urls.length + ' file tu Windows, bam Cmd+V trong Finder de dan');
  } else return;
  mine = pb.changeCount; seen = mine;
}

while (true) {
  try {
    const cc = pb.changeCount;
    if (cc !== seen) { if (cc !== mine) pushMac(); seen = cc; }
    const st = getStr('/c2/state');
    if (st) {
      const a = st.trim().split(' ');
      if (a[0] !== winSeq) { if (a[1] !== 'mac' && a[1] !== 'none') pullWin(a[1], a[0]); winSeq = a[0]; }
    }
  } catch (e) { console.log('ClipBridge: ' + e); delay(2); }
  delay(0.5);
}
";
    }
}
