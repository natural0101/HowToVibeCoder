import urllib.request,re
for url in ['https://opengameart.org/content/impact-sounds','https://opengameart.org/content/breaking-glass']:
    try:
        s=urllib.request.urlopen(url,timeout=25).read().decode()
        print(url)
        print('\n'.join(re.findall(r'href=["\x27]([^"\x27]+\.(?:zip|wav|ogg|mp3))',s)))
        print('\n'.join(x.strip() for x in s.splitlines() if 'creativecommons' in x or 'License' in x))
    except Exception as e: print(type(e).__name__,str(e))
