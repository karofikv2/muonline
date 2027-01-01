import sys,json,hashlib,subprocess,base64
from http.server import ThreadingHTTPServer,BaseHTTPRequestHandler
apk,ma=sys.argv[1],int(sys.argv[2]); b=open(apk,'rb').read()
j=json.dumps({"ma":ma,"ten":f"{ma}.0","dai":len(b),"sha256":hashlib.sha256(b).hexdigest(),"manh":1,"moi":["Dòng thử"]},ensure_ascii=False).encode()
open('/tmp/j','wb').write(j)
der=subprocess.run(['openssl','dgst','-sha256','-sign','khoa.pem','/tmp/j'],capture_output=True,check=True).stdout
def ints(d):
    i=2; r=[]
    for _ in 2*[0]:
        n=d[i+1]; r.append(d[i+2:i+2+n].lstrip(b'\0').rjust(32,b'\0')); i+=2+n
    return b''.join(r)
sig=base64.b64encode(ints(der))
class H(BaseHTTPRequestHandler):
    protocol_version='HTTP/1.1'
    def do_GET(s):
        d=sig+b'\n'+j if s.path.startswith('/cap-nhat') else b if s.path=='/app.apk' else None
        code=200; r=s.headers.get('Range')
        if d is None: s.send_response(404); s.send_header('Content-Length','0'); s.end_headers(); return
        if r: n=int(r[6:-1]); d=d[n:]; code=206
        s.send_response(code); s.send_header('Content-Length',str(len(d))); s.end_headers(); s.wfile.write(d)
ThreadingHTTPServer(('0.0.0.0',45905),H).serve_forever()
