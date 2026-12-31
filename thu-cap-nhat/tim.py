import sys,re
import xml.etree.ElementTree as E
s=sys.stdin.read(); s=s[s.find('<?xml'):s.rfind('>')+1]
try: r=E.fromstring(s.encode())
except Exception: sys.exit()
for n in r.iter('node'):
    if re.fullmatch(sys.argv[1],n.get('text') or '',re.I):
        a=list(map(int,re.findall(r'\d+',n.get('bounds')))); print((a[0]+a[2])//2,(a[1]+a[3])//2); break
