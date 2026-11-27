using System;
using System.Linq;
using System.Net;

namespace CustomBrowser;

public static class StartPage
{
    public static readonly string Token = Guid.NewGuid().ToString("N");

    public static string Build(Settings s, AppTheme t)
    {
        var parts = s.SearchEngine.Split('?', 2);
        var action = parts[0];
        var field = parts.Length > 1 ? parts[1].Split('=')[0] : "q";
        return Template
            .Replace("@@BG@@", t.Bg)
            .Replace("@@SURFACE@@", t.Surface)
            .Replace("@@FG@@", t.Fg)
            .Replace("@@DIM@@", t.Dim)
            .Replace("@@ACCENT@@", s.Accent)
            .Replace("@@ACTION@@", action)
            .Replace("@@FIELD@@", field)
            .Replace("@@TILES@@", Tiles(s))
            .Replace("@@TOKEN@@", Token);
    }

    static string Tiles(Settings s) => string.Concat(s.Shortcuts.Select(sc =>
    {
        var name = string.IsNullOrWhiteSpace(sc.Name) ? sc.Url : sc.Name;
        var letter = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
        var url = WebUtility.HtmlEncode(sc.Url);
        return $"<a class=\"tile\" href=\"{url}\" data-url=\"{url}\"><b class=\"x\" title=\"Remove\">&times;</b><i>{WebUtility.HtmlEncode(letter)}</i>{WebUtility.HtmlEncode(name)}</a>";
    })) + "<a class=\"tile\" href=\"#\" id=\"add\"><i>+</i>Add</a>";

    const string Template = """
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>New tab</title>
<style>
*{box-sizing:border-box;margin:0;padding:0}
html,body{height:100%}
body{font-family:"Segoe UI",system-ui,sans-serif;color:@@FG@@;background:@@BG@@;overflow:hidden;display:flex;align-items:center;justify-content:center}
.blob{position:fixed;border-radius:50%;filter:blur(100px);opacity:.28;animation:drift 20s ease-in-out infinite alternate}
.b1{width:520px;height:520px;background:@@ACCENT@@;top:-160px;left:-120px}
.b2{width:460px;height:460px;background:@@ACCENT@@;bottom:-180px;right:-100px;filter:blur(100px) hue-rotate(70deg);animation-delay:-8s}
@keyframes drift{to{transform:translate(90px,60px) scale(1.2)}}

main{position:relative;z-index:1;text-align:center;width:min(640px,88vw);animation:rise .9s cubic-bezier(.2,.8,.2,1) both}
@keyframes rise{from{opacity:0;transform:translateY(24px)}to{opacity:1;transform:none}}
.brand{font-size:48px;font-weight:500;letter-spacing:-1px;margin-bottom:12px}
.slogan{color:@@DIM@@;font-size:18px;margin-bottom:38px}
form input{width:100%;height:56px;border-radius:28px;border:2px solid transparent;background:@@SURFACE@@;color:@@FG@@;font-size:16px;padding:0 26px;outline:none;transition:border-color .2s,box-shadow .25s}
form input::placeholder{color:@@DIM@@}
form input:focus{border-color:@@ACCENT@@;box-shadow:0 0 0 6px rgba(127,127,127,.12),0 10px 40px rgba(0,0,0,.25)}
.tiles{display:flex;gap:18px;justify-content:center;margin-top:38px;flex-wrap:wrap}
.tile{position:relative;width:92px;text-decoration:none;color:@@FG@@;font-size:12px;transition:transform .2s}
.tile:hover{transform:translateY(-5px)}
.tile i{display:flex;width:56px;height:56px;margin:0 auto 8px;border-radius:18px;background:@@SURFACE@@;align-items:center;justify-content:center;font-style:normal;font-size:22px;font-weight:600;color:@@ACCENT@@;transition:background .2s,color .2s}
.tile:hover i{background:@@ACCENT@@;color:#fff}
.x{position:absolute;top:-6px;right:8px;width:20px;height:20px;border-radius:50%;background:@@SURFACE@@;color:@@DIM@@;font-size:14px;font-weight:400;display:none;align-items:center;justify-content:center;cursor:pointer;z-index:2}
.tile:hover .x{display:flex}
.x:hover{background:@@ACCENT@@;color:#fff}
#dlg{display:none;position:fixed;inset:0;z-index:5;background:rgba(0,0,0,.45);align-items:center;justify-content:center}
#dlg.on{display:flex}
#df{background:@@BG@@;border:1px solid rgba(127,127,127,.25);border-radius:24px;padding:28px;width:min(400px,88vw);box-shadow:0 20px 60px rgba(0,0,0,.4);text-align:left}
#df h3{font-weight:600;font-size:18px;margin-bottom:16px}
#df input{height:46px;margin-bottom:12px;border-radius:23px;font-size:15px;padding:0 20px}
.row{display:flex;gap:10px;justify-content:flex-end;margin-top:6px}
.row button{height:40px;padding:0 22px;border-radius:20px;border:0;font:inherit;font-size:14px;cursor:pointer;background:@@SURFACE@@;color:@@FG@@}
.row button.pri{background:@@ACCENT@@;color:#fff}
</style></head><body>

<div class="blob b1"></div><div class="blob b2"></div>

<main>
<div class="brand">Private Browser</div>
<div class="slogan">Your privacy is your right</div>
<form id="f" action="@@ACTION@@" method="get"><input id="q" name="@@FIELD@@" placeholder="Search the web or type a URL" autocomplete="off" autofocus></form>
<div class="tiles">@@TILES@@</div></main>
<div id="dlg"><form id="df" autocomplete="off"><h3>Add shortcut</h3>
<input id="dn" placeholder="Name">
<input id="du" placeholder="Website (example.com)" required>
<div class="row"><button type="button" id="dc">Cancel</button><button type="submit" class="pri">Add</button></div></form></div>

<script>
document.getElementById('f').addEventListener('submit',function(e){var v=document.getElementById('q').value.trim();if(/^[\w-]+(\.[\w-]+)+(\/\S*)?$/.test(v)){e.preventDefault();location.href='https://'+v;}});

var T="@@TOKEN@@";
function post(o){o.token=T;window.chrome.webview.postMessage(o);}

var dlg=document.getElementById('dlg');
document.getElementById('add').addEventListener('click',function(e){e.preventDefault();dlg.classList.add('on');document.getElementById('dn').focus();});
document.getElementById('dc').addEventListener('click',function(){dlg.classList.remove('on');});
dlg.addEventListener('mousedown',function(e){if(e.target===dlg)dlg.classList.remove('on');});
document.addEventListener('keydown',function(e){if(e.key==='Escape')dlg.classList.remove('on');});
document.getElementById('df').addEventListener('submit',function(e){e.preventDefault();post({type:'add',name:document.getElementById('dn').value,url:document.getElementById('du').value});});
document.querySelectorAll('.x').forEach(function(x){x.addEventListener('click',function(e){e.preventDefault();e.stopPropagation();post({type:'remove',url:x.parentNode.getAttribute('data-url')});});});
</script></body></html>
""";
}