#!/usr/bin/env python3

from __future__ import print_function

import argparse
from PIL import Image
import os
import sys
import math
import ast
from shutil import which as find_executable
import subprocess

Image.MAX_IMAGE_PIXELS = None

try:
    nona = find_executable('nona')
except KeyError:
    nona = None

ANTIALIAS = Image.Resampling.LANCZOS if hasattr(Image, "Resampling") else Image.ANTIALIAS


class GenParser(argparse.ArgumentParser):
    def error(self, message):
        if '--nona' in message:
            sys.stderr.write(
                '''IMPORTANT: The location of the nona utility (from Hugin) must be specified
           with -n, since it was not found on the PATH!\n\n'''
            )
        super(GenParser, self).error(message)


def normalize_cube_size(raw_size):
    allowed = [1024, 1536, 2048, 2560, 3072, 4096, 6144, 8192]

    for size in reversed(allowed):
        if raw_size >= size:
            return size

    return 1024


parser = GenParser(
    description='Generate a Pannellum multires tile set from a full or partial equirectangular or cylindrical panorama.',
    formatter_class=argparse.ArgumentDefaultsHelpFormatter
)

parser.add_argument('inputFile', metavar='INPUT', help='panorama to be processed')
parser.add_argument('-C', '--cylindrical', action='store_true', help='input projection is cylindrical (default is equirectangular)')
parser.add_argument('-H', '--haov', dest='haov', default=-1, type=float, help='horizontal angle of view (defaults to 360.0 for full panorama)')
parser.add_argument('-F', '--hfov', dest='hfov', default=100.0, type=float, help='starting horizontal field of view (defaults to 100.0)')
parser.add_argument('-V', '--vaov', dest='vaov', default=-1, type=float, help='vertical angle of view (defaults to 180.0)')
parser.add_argument('-O', '--voffset', dest='vOffset', default=0.0, type=float, help='starting pitch position (defaults to 0.0)')
parser.add_argument('-e', '--horizon', dest='horizon', default=0.0, type=int, help='offset of the horizon in pixels (negative if above middle, defaults to 0)')
parser.add_argument('-o', '--output', dest='output', default='./output', help='output directory')
parser.add_argument('-s', '--tilesize', dest='tileSize', default=512, type=int, help='tile size in pixels')
parser.add_argument('-f', '--fallbacksize', dest='fallbackSize', default=1024, type=int, help='fallback tile size in pixels')
parser.add_argument('-c', '--cubesize', dest='cubeSize', default=0, type=int, help='cube size in pixels, or 0 to auto-calculate')
parser.add_argument('-b', '--backgroundcolor', dest='backgroundColor', default="[0.0, 0.0, 0.0]", type=str, help='RGB triple [0,1] for background color')
parser.add_argument('-B', '--avoidbackground', action='store_true', help='viewer should limit view to avoid showing background')
parser.add_argument('-a', '--autoload', action='store_true', help='automatically load panorama in viewer')
parser.add_argument('-q', '--quality', dest='quality', default=96, type=int, help='output JPEG quality 0-100')
parser.add_argument('--png', action='store_true', help='output PNG tiles instead of JPEG tiles')
parser.add_argument('--thumbnailsize', dest='thumbnailSize', default=0, type=int, help='thumbnail disabled for clean multires')
parser.add_argument('--cleanconfig', action='store_true', help='write minimal config without preview fields')
parser.add_argument('-n', '--nona', default=nona, required=nona is None, metavar='EXECUTABLE', help='location of the nona executable to use')
parser.add_argument('-G', '--gpu', action='store_true', help='perform image remapping by nona on the GPU')
parser.add_argument('-d', '--debug', action='store_true', help='debug mode (print status info and keep intermediate files)')
args = parser.parse_args()

if os.path.exists(args.output):
    print('Output directory "' + args.output + '" already exists')
    if not args.debug:
        sys.exit(1)
else:
    os.makedirs(args.output)

print('Processing input image information...')
origWidth, origHeight = Image.open(args.inputFile).size

haov = args.haov
if haov == -1:
    if args.cylindrical or float(origWidth) / origHeight == 2:
        print('Assuming --haov 360.0')
        haov = 360.0
    else:
        print('Unless given the --haov option, equirectangular input image must be a full panorama!')
        sys.exit(1)

vaov = args.vaov
if vaov == -1:
    if args.cylindrical or float(origWidth) / origHeight == 2:
        print('Assuming --vaov 180.0')
        vaov = 180.0
    else:
        print('Unless given the --vaov option, equirectangular input image must be a full panorama!')
        sys.exit(1)

if args.cubeSize != 0:
    cubeSize = args.cubeSize
else:
    rawCubeSize = 8 * int((360 / haov) * origWidth / math.pi / 8)
    cubeSize = normalize_cube_size(rawCubeSize)

tileSize = min(args.tileSize, cubeSize)
levels = int(math.ceil(math.log(float(cubeSize) / tileSize, 2))) + 1
if int(cubeSize / 2 ** (levels - 2)) == tileSize:
    levels -= 1

origHeightStr = str(origHeight)
origWidthStr = str(origWidth)
origFilename = os.path.join(os.getcwd(), args.inputFile)

extension = '.png' if args.png else '.jpg'
partialPano = True if args.haov != -1 and args.vaov != -1 else False
colorList = ast.literal_eval(args.backgroundColor)
colorTuple = (int(colorList[0] * 255), int(colorList[1] * 255), int(colorList[2] * 255))

if args.debug:
    print('Input Width: ' + str(origWidth))
    print('Input Height: ' + str(origHeight))
    print('haov: ' + str(haov))
    print('vaov: ' + str(vaov))
    print('cubeResolution: ' + str(cubeSize))
    print('tileResolution: ' + str(tileSize))
    print('maxLevel: ' + str(levels))
    print('fallbackSize: ' + str(args.fallbackSize))
    print('quality: ' + str(args.quality))
    print('format: ' + ('png' if args.png else 'jpg'))

print('Generating cube faces...')

faceLetters = ['f', 'b', 'u', 'd', 'l', 'r']
projection = "f1" if args.cylindrical else "f4"
pitch = 0

text = []
facestr = 'i a0 b0 c0 d0 e' + str(args.horizon) + ' ' + projection + ' h' + origHeightStr + ' w' + origWidthStr + ' n"' + origFilename + '" r0 v' + str(haov)
text.append('p E0 R0 f0 h' + str(cubeSize) + ' w' + str(cubeSize) + ' n"TIFF_m" u0 v90')
text.append('m g1 i0 m2 p0.00784314')
text.append(facestr + ' p' + str(pitch + 0) + ' y0')
text.append(facestr + ' p' + str(pitch + 0) + ' y180')
text.append(facestr + ' p' + str(pitch - 90) + ' y0')
text.append(facestr + ' p' + str(pitch + 90) + ' y0')
text.append(facestr + ' p' + str(pitch + 0) + ' y90')
text.append(facestr + ' p' + str(pitch + 0) + ' y-90')
text.append('v')
text.append('*')
text = '\n'.join(text)

ptoPath = os.path.join(args.output, 'cubic.pto')
with open(ptoPath, 'w') as f:
    f.write(text)

subprocess.check_call([
    args.nona,
    ('-g' if args.gpu else '-d'),
    '-o',
    os.path.join(args.output, 'face'),
    ptoPath
])

faces = ['face0000.tif', 'face0001.tif', 'face0002.tif', 'face0003.tif', 'face0004.tif', 'face0005.tif']

print('Generating tiles...')

for f in range(0, 6):
    size = cubeSize
    facePath = os.path.join(args.output, faces[f])
    faceExists = os.path.exists(facePath)

    if not faceExists:
        continue

    face = Image.open(facePath)

    for level in range(levels, 0, -1):
        levelDir = os.path.join(args.output, str(level))
        if not os.path.exists(levelDir):
            os.makedirs(levelDir)

        tiles = int(math.ceil(float(size) / tileSize))

        if level < levels:
            face = face.resize([size, size], ANTIALIAS)

        for i in range(0, tiles):
            for j in range(0, tiles):
                left = j * tileSize
                upper = i * tileSize
                right = min(j * args.tileSize + args.tileSize, size)
                lower = min(i * args.tileSize + args.tileSize, size)

                tile = face.crop([left, upper, right, lower])

                if partialPano:
                    colors = tile.getcolors(1)
                    if colors is not None and colors[0][1] == colorTuple:
                        continue

                if tile.mode in ('RGBA', 'LA'):
                    background = Image.new(tile.mode[:-1], tile.size, colorTuple)
                    background.paste(tile, tile.split()[-1])
                    tile = background

                savePath = os.path.join(levelDir, faceLetters[f] + str(i) + '_' + str(j) + extension)

                if extension == '.jpg':
                    tile.save(
                        savePath,
                        quality=args.quality,
                        optimize=True,
                        subsampling=0
                    )
                else:
                    tile.save(savePath)

        size = int(size / 2)

if args.fallbackSize > 0:
    print('Generating fallback tiles...')
    fallbackDir = os.path.join(args.output, 'fallback')
    if not os.path.exists(fallbackDir):
        os.makedirs(fallbackDir)

    for f in range(0, 6):
        facePath = os.path.join(args.output, faces[f])
        if os.path.exists(facePath):
            face = Image.open(facePath)

            if face.mode in ('RGBA', 'LA'):
                background = Image.new(face.mode[:-1], face.size, colorTuple)
                background.paste(face, face.split()[-1])
                face = background

            face = face.resize([args.fallbackSize, args.fallbackSize], ANTIALIAS)
            fallbackSavePath = os.path.join(fallbackDir, faceLetters[f] + extension)

            if extension == '.jpg':
                face.save(
                    fallbackSavePath,
                    quality=max(args.quality, 96),
                    optimize=True,
                    subsampling=0
                )
            else:
                face.save(fallbackSavePath)

if not args.debug:
    if os.path.exists(ptoPath):
        os.remove(ptoPath)

    for face in faces:
        facePath = os.path.join(args.output, face)
        if os.path.exists(facePath):
            os.remove(facePath)

print('Generating config.json...')

text = []
text.append('{')
text.append('    "hfov": ' + str(args.hfov) + ',')

if haov < 360:
    text.append('    "haov": ' + str(haov) + ',')
    text.append('    "minYaw": ' + str(-haov / 2 + 0) + ',')
    text.append('    "yaw": ' + str(-haov / 2 + args.hfov / 2) + ',')
    text.append('    "maxYaw": ' + str(+haov / 2 + 0) + ',')

if vaov < 180:
    text.append('    "vaov": ' + str(vaov) + ',')
    text.append('    "vOffset": ' + str(args.vOffset) + ',')
    text.append('    "minPitch": ' + str(-vaov / 2 + args.vOffset) + ',')
    text.append('    "pitch": ' + str(args.vOffset) + ',')
    text.append('    "maxPitch": ' + str(+vaov / 2 + args.vOffset) + ',')

if colorTuple != (0, 0, 0):
    text.append('    "backgroundColor": ' + args.backgroundColor + ',')

if args.avoidbackground and (haov < 360 or vaov < 180):
    text.append('    "avoidShowingBackground": true,')

if args.autoload:
    text.append('    "autoLoad": true,')

text.append('    "type": "multires",')
text.append('    "multiRes": {')
text.append('        "path": "/%l/%s%y_%x",')

if args.fallbackSize > 0:
    text.append('        "fallbackPath": "/fallback/%s",')

text.append('        "extension": "' + extension[1:] + '",')
text.append('        "tileResolution": ' + str(tileSize) + ',')
text.append('        "maxLevel": ' + str(levels) + ',')
text.append('        "cubeResolution": ' + str(cubeSize))
text.append('    }')
text.append('}')

text = '\n'.join(text)

with open(os.path.join(args.output, 'config.json'), 'w') as f:
    f.write(text)

print('Done.')
print('Output: ' + os.path.abspath(args.output))
print('tileResolution = ' + str(tileSize))
print('maxLevel = ' + str(levels))
print('cubeResolution = ' + str(cubeSize))
print('extension = ' + extension[1:])