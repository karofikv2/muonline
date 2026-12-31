#!/bin/bash
cd thu-cap-nhat; mkdir -p anh; P=mu.thu.capnhat
chup(){ adb exec-out screencap -p > anh/$1.png; }
chu(){ adb shell uiautomator dump /sdcard/d.xml >/dev/null 2>&1; adb shell cat /sdcard/d.xml; }
bam(){ for i in $(seq 1 ${2:-30}); do xy=$(chu | python3 -c "
import sys,re
for n in re.findall(r'<node[^>]*>',sys.stdin.read()):
    t=re.search(r' text=\"([^\"]*)\"',n).group(1); b=re.search(r'bounds=\"\[(\d+),(\d+)\]\[(\d+),(\d+)\]',n)
    if re.fullmatch(sys.argv[1],t,re.I): a=list(map(int,b.groups())); print((a[0]+a[2])//2,(a[1]+a[3])//2); break
" "$1"); [ -n "$xy" ] && { echo "bam $1 ($xy)"; adb shell input tap $xy; return 0; }; sleep 1; done; echo "KHONG THAY $1"; chu | grep -o ' text="[^"]\+"'; return 1; }
ban(){ adb shell dumpsys package $P | grep -m1 -o 'versionCode=[0-9]*'; }
cho(){ for i in $(seq 1 60); do [ "$(ban)" = "versionCode=$1" ] && { echo "DA LEN BAN $1"; return 0; }; sleep 1; done; echo "KHONG LEN BAN $1: $(ban)"; return 1; }
adb logcat -c; adb install v1.apk; ban
python3 may-chu.py v2.apk 2 & S=$!; sleep 1
adb shell am start -n $(adb shell cmd package resolve-activity --brief $P | tail -1)
sleep 8; chup 1-hoi; bam 'Cập nhật'; sleep 2; chup 2-quyen; bam 'Mở cài đặt'; sleep 3; chup 3-caidat; bam 'Allow from this source'; sleep 2
adb shell pidof $P || echo 'APP BI DONG KHI CAP QUYEN'; adb shell input keyevent 4; sleep 2; chup 4-tai
adb shell pidof $P || { adb shell am start -n $(adb shell cmd package resolve-activity --brief $P | tail -1); sleep 6; bam 'Cập nhật'; }
bam 'Update' 40; chup 5-xacnhan; cho 2; sleep 3; chup 6-sau
adb shell dumpsys package $P | grep -i installer; kill $S; sleep 1
echo '== lan hai'; python3 may-chu.py v3.apk 3 & S=$!; sleep 1
adb shell am start -n $(adb shell cmd package resolve-activity --brief $P | tail -1); sleep 6; chup 7-hoi2; bam 'Cập nhật'
for i in 1 2 3 4 5 6; do sleep 1; [ $i = 2 ] && chup 8-dangcai; done; chup 9-sau2; cho 3 || { chu | grep -o ' text="[^"]\+"'; }
adb logcat -d | grep -E 'MuUpdate|AndroidRuntime|FATAL' | tail -40; kill $S; exit 0
