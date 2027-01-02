"""The web pages of the test network. `answer` gets a request, and returns the answer and whether
the connection ends after it."""
import re
from pathlib import Path

IMAGES = Path(__file__).resolve().parents[2] / "tests/data/images"

FIRST = b"""<!DOCTYPE html>
<html><head><title>The first &amp; best page</title>
<style>p { color: red }</style><script>if (1 < 2) document.write("<p>no</p>");</script></head>
<body><!-- not <b>this</b> --><h1>A heading</h1>
<p>Some   text with
a <a class=x href="/second?a=1&amp;b=2">first link</a> and <b>bold</b>.<br>After a break</p>
<ul><li>one<li><p>two</p><ul><li>inner</ul></ul>
<pre>  as
    written</pre>
<p>1 &lt; 2 &#65;&#x42; &nosuch; caf\xc3\xa9 &mdash; \xe2\x80\x9cquoted\xe2\x80\x9d a < b
<table><tr><td>left<td>right</table>
<img src=x alt="a picture"><a href='down/third.html'>third</a><a>no link</a>
</body></html>"""
PAGES = {
    "/": ("200 OK", "text/html; charset=utf-8", FIRST),
    "/second?a=1&b=2": ("200 OK", "text/html",
                        b"<p>second, with <a href='#x'>here</a> <a href='mailto:a@b'>mail</a> "
                        b"<a href='https://gate.test/'>safe</a> <a href='/'>back</a>"),
    "/down/third.html": ("200 OK", "text/html", b"<title>Third</title><a href='../plain'>up</a>"),
    "/plain": ("200 OK", "text/plain", b"plain <b>text</b>\r\n  second line &amp;\r\n"),
    "/picture": ("200 OK", "image/png", b"\x89PNG"),
    "/long": ("200 OK", "text/html", b"<p>" + b"word " * 80000),
    "/lines": ("200 OK", "text/html", b"<br>" * 20000),
    "/files/data.bin?v=1": ("200 OK", "application/octet-stream", bytes(i * 7 + (i >> 8) & 255 for i in range(700000))),
    # Images in a page: one twice and in two sizes, one in a link, one behind another address, and some that cannot be shown
    "/album/": ("200 OK", "text/html", b"""<title>Album</title>before<img src=colours.png alt=first>after
<ul><li><img src='colours.png' width=74></ul><a href=/plain><img src="/album/half.jpg" alt=linked></a>
<img src=https://gate.test/x.png alt=safe><img src=data:image/png;base64,x alt=inside><img src=none.png alt=none>
<img src=/plain alt=text><img src=moved.bmp width=10 height=5 alt=moved><img src=dot.gif width=1 height=1>
<img src=two.png width=50%>end"""),
    "/mixed": ("200 OK", "text/html", b"<p>mixed</p><img src=https://gate.test/album/two.png alt=safe><img src=http://gate.test/album/two.png alt=unsafe>"
                                      b"<img src=/album/two.png alt=same><a href=//gate.test/plain>other</a>"),
    "/moving": ("200 OK", "text/html", b"<img src=moving.gif><img src=moving.gif width=40>"),
    "/moving.gif": ("200 OK", "image/gif", (IMAGES / "moving.gif").read_bytes()),
    "/album/colours.png": ("200 OK", "image/png", (IMAGES / "colours.png").read_bytes()),
    "/album/half.jpg": ("200 OK", "text/plain", (IMAGES / "half.jpg").read_bytes()),
    "/album/hole.ico": ("200 OK", "image/x-icon", (IMAGES / "hole.ico").read_bytes()),
    "/album/two.png": ("200 OK", "image/png", (IMAGES / "two.png").read_bytes()),
    "/a%20b": ("200 OK", "text/plain", b"a blank"),
}
# These have a length in the first part, which can be wrong.
LENGTHS = {"/exact": b"Content-Length: 5", "/less": b"Content-Length: 50", "/more": b"Content-Length: 3",
           "/odd": b"Content-Length: five", "/pieces": b"Transfer-Encoding: chunked"}
MOVED = {"/old": "/plain", "/moved-file": "/files/data.bin?v=1", "/circle": "/circle", "/album/moved.bmp": "/album/hole.ico", "/safe": "https://gate.test/plain", "/unsafe": "http://gate.test/plain"}


def answer(request):
    first, *lines = request.decode("latin-1").split("\r\n")
    path = first.split(" ")[1]
    if not first.startswith("GET ") or not first.endswith(" HTTP/1.0") \
            or not any(re.fullmatch(r"Host: gate\.test(:\d+)?", line) for line in lines):
        return b"HTTP/1.0 400 Bad Request\r\n\r\nbad request", True
    if path == "/slow":
        return b"", False
    if path == "/nonsense":
        return b"what is this, a server?\r\n", True
    if path == "/headless":
        return b"HTTP/1.0 200 OK\r\nContent-Type: text", True
    if path.startswith("/random"):          # damaged, but always in the same way
        import random
        chance, data = random.Random(int(path[7:])), bytearray(FIRST)
        for _ in range(40):
            data[chance.randrange(len(data))] = chance.choice(b"<>&;\"'=/#! a\0\xe2\xff")
        return b"HTTP/1.0 200 OK\r\n\r\n" + bytes(data[:chance.randrange(len(data))]), True
    if path in LENGTHS:
        return b"HTTP/1.0 200 OK\r\n" + LENGTHS[path] + b"\r\n\r\nhello", True
    if path in MOVED:
        return f"HTTP/1.0 301 Moved\r\nLocation: {MOVED[path]}\r\n\r\n".encode(), True
    status, kind, text = PAGES.get(path, ("404 Not Found", "text/html", b"<h1>Not there</h1>"))
    return f"HTTP/1.0 {status}\r\nServer: test\r\ncontent-type: {kind}\r\n\r\n".encode() + text, True
