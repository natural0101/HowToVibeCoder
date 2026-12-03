from pathlib import Path
import urllib.request,re,json,zipfile,io
base=Path(__file__).parent
url='https://kenney.nl/assets/impact-sounds'
html=urllib.request.urlopen(url,timeout=25).read().decode()
links=re.findall(r'href=["\x27]([^"\x27]+)',html)
download_id=re.search(r"data-download-id='([^']+)'",html).group(1)
response=json.loads(urllib.request.urlopen('https://kenney.nl/download-link/'+download_id,timeout=25).read())
print(response)
link=response.get('url') or response.get('link')
if link:
    raw=urllib.request.urlopen(link,timeout=30).read()
    (base/'kenney_impact_sounds.zip').write_bytes(raw)
    archive=zipfile.ZipFile(io.BytesIO(raw))
    print('\n'.join(archive.namelist()))
