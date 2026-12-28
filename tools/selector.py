"""Build the offline selector next to a SeaLink versions.json manifest."""
import argparse
import hashlib
import json
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]


def render(directory):
    rows = json.loads((directory / 'versions.json').read_text(encoding='utf-8'))
    seen = set()
    for row in rows:
        key = row['mc'], row['loader']
        file = row['file']
        if (key in seen or key[1] not in ('NeoForge', 'Forge', 'Fabric')
                or not re.fullmatch(r'1\.\d+(?:\.\d+)?',key[0])
                or file != f'mods/{key[1]}/sealink-{key[1].lower()}-{key[0]}-1.2.1.jar'
                or row['java'] not in (17, 21)):
            raise ValueError('Invalid build or duplicate entry')
        if hashlib.sha256((directory/file).read_bytes()).hexdigest() != row['sha256']:
            raise ValueError('JAR checksum mismatch: '+file)
        seen.add(key)
    template = (root/'tools/selector.template.html').read_text(encoding='utf-8')
    detector = (root/'SeaLink/detect.cjs').read_text(encoding='utf-8')
    data = json.dumps(rows,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
    html = template.replace('__DETECTOR__',detector).replace('__MANIFEST__',data)
    (directory/'index.html').write_text(html,encoding='utf-8',newline='\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('directory', type=Path, help='Release folder with versions.json and mods/')
    render(parser.parse_args().directory)

