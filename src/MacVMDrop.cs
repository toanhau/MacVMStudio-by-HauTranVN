// MacVM Drop - truyen file + clipboard 2 chieu Windows <-> macOS VM (QEMU SLIRP)
// Chi nghe 127.0.0.1 nen khong can Admin/urlacl, khong lo ra mang LAN.
// Trong VM, 10.0.2.2 cua SLIRP = 127.0.0.1 cua Windows.
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class MacVMDrop {
    static string Root;
    static int Port = 18765;

    [STAThread]
    static void Main(string[] args) {
        Root = args.Length > 0 ? args[0] : @"C:\MacVM-Share";
        if (args.Length > 1) int.TryParse(args[1], out Port);
        Directory.CreateDirectory(Root);
        var l = new HttpListener();
        l.Prefixes.Add("http://127.0.0.1:" + Port + "/");
        l.Start();
        ClipBridge.Port = Port;
        ClipBridge.Log = Console.WriteLine;
        Console.WriteLine("MacVM Drop dang chay. Thu muc: " + Root);
        Console.WriteLine("Trong macOS mo Safari: http://10.0.2.2:" + Port);
        Console.WriteLine("Dong bo clipboard: trong Terminal macOS chay:");
        Console.WriteLine("  curl -s http://10.0.2.2:" + Port + "/agent.sh | sh");
        while (true) {
            var ctx = l.GetContext();
            ThreadPool.QueueUserWorkItem(_ => Handle(ctx));
        }
    }

    static string Safe(string name) {
        name = Path.GetFileName(name ?? "");
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        if (name == "" || name == "." || name == "..") throw new Exception("ten file sai");
        return name;
    }

    static void Handle(HttpListenerContext ctx) {
        var req = ctx.Request; var res = ctx.Response;
        try {
            if (!ClipBridge.IsTrustedRequest(req, Port)) { res.StatusCode = 403; Send(res, "forbidden", "text/plain"); return; }
            if (ClipBridge.Handle(ctx)) return;
            string p = req.Url.AbsolutePath;
            if (p == "/" ) Send(res, Page(), "text/html; charset=utf-8");
            else if (p == "/list") Send(res, List(), "application/json; charset=utf-8");
            else if (p.StartsWith("/f/") && req.HttpMethod == "GET") {
                var f = Path.Combine(Root, Safe(Uri.UnescapeDataString(p.Substring(3))));
                if (!File.Exists(f)) { res.StatusCode = 404; res.Close(); return; }
                res.ContentType = "application/octet-stream";
                res.AddHeader("Content-Disposition", "attachment; filename*=UTF-8''" + Uri.EscapeDataString(Path.GetFileName(f)));
                using (var fs = File.OpenRead(f)) { res.ContentLength64 = fs.Length; fs.CopyTo(res.OutputStream, 1 << 20); }
                res.Close();
                Console.WriteLine("[Mac tai] " + Path.GetFileName(f));
            }
            else if (p == "/up" && (req.HttpMethod == "PUT" || req.HttpMethod == "POST")) {
                string q = req.Url.Query.TrimStart('?'), raw = "";
                foreach (var kv in q.Split('&')) if (kv.StartsWith("name=")) raw = kv.Substring(5);
                var name = Safe(Uri.UnescapeDataString(raw.Replace('+', ' ')));
                var f = Path.Combine(Root, name); var tmp = f + ".part";
                using (var fs = File.Create(tmp)) req.InputStream.CopyTo(fs, 1 << 20);
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
                Send(res, "ok", "text/plain");
                Console.WriteLine("[Mac gui] " + name);
            }
            else if (p == "/clip" && req.HttpMethod == "GET") Send(res, ClipGet(), "text/plain; charset=utf-8");
            else if (p == "/clip") {
                string t; using (var r = new StreamReader(req.InputStream, Encoding.UTF8)) t = r.ReadToEnd();
                ClipSet(t); Send(res, "ok", "text/plain");
            }
            else if (p == "/agent.sh") Send(res, Agent(), "text/plain; charset=utf-8");
            else { res.StatusCode = 404; res.Close(); }
        } catch (Exception e) {
            try { res.StatusCode = 500; Send(res, e.Message, "text/plain"); } catch {}
            Console.WriteLine("[loi] " + e.Message);
        }
    }

    static void Send(HttpListenerResponse res, string s, string type) {
        var b = Encoding.UTF8.GetBytes(s);
        res.ContentType = type; res.ContentLength64 = b.Length;
        res.OutputStream.Write(b, 0, b.Length); res.Close();
    }

    static string J(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

    static string List() {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var f in new DirectoryInfo(Root).GetFiles()) {
            if (f.Name.EndsWith(".part")) continue;
            if (!first) sb.Append(","); first = false;
            sb.AppendFormat("{{\"n\":\"{0}\",\"s\":{1},\"t\":\"{2:yyyy-MM-dd HH:mm}\"}}", J(f.Name), f.Length, f.LastWriteTime);
        }
        return sb.Append("]").ToString();
    }

    // Clipboard Windows phai chay tren thread STA
    static string ClipGet() {
        string r = "";
        var t = new Thread(() => { try { if (Clipboard.ContainsText()) r = Clipboard.GetText(); } catch {} });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        return r;
    }
    static void ClipSet(string s) {
        var t = new Thread(() => { try { if (s.Length > 0) Clipboard.SetText(s); } catch {} });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
    }

    static string Agent() {
        return "#!/bin/sh\n" +
"# MacVM Drop: dong bo clipboard chu 2 chieu. Ctrl+C de dung.\n" +
"export LANG=en_US.UTF-8\n" +
"S=http://10.0.2.2:" + Port + "\n" +
"last=\"$(pbpaste)\"\n" +
"echo \"Dang dong bo clipboard voi Windows...\"\n" +
"while true; do\n" +
"  m=\"$(pbpaste)\"\n" +
"  if [ \"$m\" != \"$last\" ]; then printf '%s' \"$m\" | curl -s -m 3 -X POST --data-binary @- $S/clip >/dev/null; last=\"$m\"\n" +
"  else w=\"$(curl -s -m 3 $S/clip)\"; if [ -n \"$w\" ] && [ \"$w\" != \"$last\" ]; then printf '%s' \"$w\" | pbcopy; last=\"$w\"; fi; fi\n" +
"  sleep 1\n" +
"done\n";
    }

    static string Page() {
        return @"<!doctype html><html><head><meta charset='utf-8'><title>MacVM Drop</title>
<meta name='viewport' content='width=device-width'>
<style>body{font:15px -apple-system,sans-serif;background:#1e1e1e;color:#eee;max-width:820px;margin:30px auto;padding:0 16px}
#drop{border:2px dashed #666;border-radius:14px;padding:40px;text-align:center;cursor:pointer}
#drop.on{border-color:#0a84ff;background:#0a84ff22}
table{width:100%;border-collapse:collapse;margin-top:20px}td{padding:8px;border-bottom:1px solid #333}
a{color:#0a84ff;text-decoration:none}.bar{height:6px;background:#0a84ff;width:0;border-radius:3px}
.job{margin:6px 0;font-size:13px}</style></head><body>
<h2>MacVM Drop &middot; Windows &harr; macOS</h2>
<div id='drop'>Keo tha file vao day de gui sang Windows<br><small>(hoac bam de chon file)</small></div>
<input type='file' id='pick' multiple hidden>
<div id='jobs'></div>
<h3>File ben Windows (C:\MacVM-Share)</h3><table id='t'></table>
<script>
const d=document.getElementById('drop'),pk=document.getElementById('pick');
d.onclick=()=>pk.click();pk.onchange=()=>[...pk.files].forEach(up);
d.ondragover=e=>{e.preventDefault();d.classList.add('on')};d.ondragleave=()=>d.classList.remove('on');
d.ondrop=e=>{e.preventDefault();d.classList.remove('on');[...e.dataTransfer.files].forEach(up)};
function sz(b){return b>1e9?(b/1e9).toFixed(2)+' GB':b>1e6?(b/1e6).toFixed(1)+' MB':(b/1e3).toFixed(0)+' KB'}
function up(f){const j=document.createElement('div');j.className='job';j.innerHTML=f.name+' <div class=bar></div>';
document.getElementById('jobs').appendChild(j);const x=new XMLHttpRequest();
x.upload.onprogress=e=>j.querySelector('.bar').style.width=(e.loaded/e.total*100)+'%';
x.onload=()=>{j.firstChild.textContent=f.name+' - xong ';load()};x.onerror=()=>j.firstChild.textContent=f.name+' - LOI ';
x.open('PUT','/up?name='+encodeURIComponent(f.name));x.send(f)}
async function load(){const l=await(await fetch('/list')).json();
document.getElementById('t').innerHTML=l.map(f=>`<tr><td><a href='/f/${encodeURIComponent(f.n)}'>${f.n.replace(/[&<>""']/g,c=>'&#'+c.charCodeAt(0)+';')}</a></td><td>${sz(f.s)}</td><td>${f.t}</td></tr>`).join('')||'<tr><td>Chua co file</td></tr>'}
load();setInterval(load,3000);
</script></body></html>";
    }
}
