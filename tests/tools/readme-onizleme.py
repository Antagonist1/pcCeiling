# README.md ve README.tr.md'nin GitHub'a yakin gorunumu (yalniz yerel onizleme; kullanici onayi icin).
# Kucuk bir cevirici: README'lerin kullandigi alt kume (baslik, paragraf, madde, kod blogu, ham <p>/<img>, **kalin**, `kod`, [baglanti]).
# Kullanim: python tests\tools\readme-onizleme.py   ->   tests\tools\out\readme-onizleme.html (iki dil, sekmeli)
import html, os, re

here = os.path.dirname(os.path.abspath(__file__))
kok = os.path.dirname(os.path.dirname(here))
out = os.path.join(here, 'out')
os.makedirs(out, exist_ok=True)


def inline(t):
    t = html.escape(t, quote=False)
    t = re.sub(r'`([^`]+)`', r'<code>\1</code>', t)
    t = re.sub(r'\*\*([^*]+)\*\*', r'<strong>\1</strong>', t)
    t = re.sub(r'\[([^\]]+)\]\(([^)]+)\)', r'<a href="\2">\1</a>', t)
    return t


def convert(md):
    lines = md.replace('\r\n', '\n').split('\n')
    body, i = [], 0
    while i < len(lines):
        ln = lines[i]
        if ln.startswith('```'):
            code = []
            i += 1
            while i < len(lines) and not lines[i].startswith('```'):
                code.append(lines[i]); i += 1
            body.append('<pre><code>' + html.escape('\n'.join(code)) + '</code></pre>')
            i += 1
        elif re.match(r'#{1,3} ', ln):
            n = len(ln.split(' ')[0])
            body.append('<h%d>%s</h%d>' % (n, inline(ln[n + 1:]), n))
            i += 1
        elif ln.startswith('- '):
            items = []
            while i < len(lines) and lines[i].startswith('- '):
                items.append('<li>' + inline(lines[i][2:]) + '</li>'); i += 1
            body.append('<ul>' + ''.join(items) + '</ul>')
        elif ln.startswith('<'):
            raw = []
            while i < len(lines) and lines[i].strip():
                raw.append(lines[i]); i += 1
            body.append('\n'.join(raw))
        elif ln.strip():
            para = []
            while i < len(lines) and lines[i].strip() and not lines[i].startswith(('#', '- ', '```', '<')):
                para.append(lines[i]); i += 1
            body.append('<p>' + inline(' '.join(para)) + '</p>')
        else:
            i += 1
    return '\n'.join(body)


def read(name):
    s = open(os.path.join(kok, name), encoding='utf-8').read()
    html_body = convert(s)
    # Resimler projedeki .github\img klasorunden gelir; dosya yoksa tarayici alt metni gosterir
    return html_body.replace('src=".github/img/', 'src="' + (kok.replace('\\', '/')).join(['file:///', '/.github/img/']))


page = '''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>README onizleme</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<style>
:root{color-scheme:light dark;--bg:#fff;--fg:#1f2328;--mut:#59636e;--line:#d1d9e0;--code:#f6f8fa;--link:#0969da}
@media (prefers-color-scheme:dark){:root{--bg:#0d1117;--fg:#f0f6fc;--mut:#9198a1;--line:#3d444d;--code:#151b23;--link:#4493f8}}
body{margin:0;background:var(--bg);color:var(--fg);font:16px/1.5 -apple-system,"Segoe UI",system-ui,sans-serif}
.bar{display:flex;gap:6px;max-width:900px;margin:0 auto;padding:16px 16px 0}
.bar button{font:inherit;padding:6px 14px;border:1px solid var(--line);background:transparent;color:var(--fg);border-radius:8px;cursor:pointer}
.bar button[aria-selected=true]{background:var(--code);font-weight:600}
.bar span{margin-left:auto;color:var(--mut);font-size:13px;align-self:center}
article{max-width:900px;margin:0 auto;padding:8px 16px 48px;border:1px solid var(--line);border-radius:8px;margin-top:12px;padding:24px 32px 40px}
h1,h2{border-bottom:1px solid var(--line);padding-bottom:.3em}
h1{font-size:2em}h2{font-size:1.5em;margin-top:24px}
a{color:var(--link);text-decoration:none}a:hover{text-decoration:underline}
code{background:color-mix(in srgb,var(--mut) 20%,transparent);padding:.2em .4em;border-radius:6px;font-size:85%}
pre{background:var(--code);padding:16px;border-radius:6px;overflow:auto}pre code{background:none;padding:0}
img{max-width:100%;border-radius:6px}
li{margin:.25em 0}
sub{color:var(--mut)}
[hidden]{display:none}
</style></head><body>
<div class="bar" role="tablist">
<button role="tab" aria-selected="true" data-t="en">README.md</button>
<button role="tab" aria-selected="false" data-t="tr">README.tr.md</button>
<span>GitHub gorunumune yakin yerel onizleme</span></div>
<article id="en">@@EN@@</article>
<article id="tr" hidden>@@TR@@</article>
<script>
document.querySelectorAll('.bar button').forEach(function(b){b.onclick=function(){
document.querySelectorAll('.bar button').forEach(function(x){x.setAttribute('aria-selected',x===b)});
['en','tr'].forEach(function(t){document.getElementById(t).hidden=(t!==b.dataset.t)});};});
</script></body></html>
'''

with open(os.path.join(out, 'readme-onizleme.html'), 'w', encoding='utf-8') as f:
    f.write(page.replace('@@EN@@', read('README.md')).replace('@@TR@@', read('README.tr.md')))
print('tests\\tools\\out\\readme-onizleme.html yazildi')
