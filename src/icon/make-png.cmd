:: https://imagemagick.org/script/download.php#windows

set path=%PATH%;c:\Program Files\ImageMagick-7.1.1-Q16-HDRI
magick -background none -density 384 hstwb-installer.svg -trim +repage -resize 1024x1024 -gravity center -extent 1024x1024 PNG32:hstwb-installer.png
magick hstwb-installer.png -resize 512x512 PNG32:hstwb-installer-512x512.png
magick hstwb-installer.png -resize 256x256 PNG32:hstwb-installer-256x256.png
magick hstwb-installer.png -resize 128x128 PNG32:hstwb-installer-128x128.png
magick hstwb-installer.png -resize 64x64 PNG32:hstwb-installer-64x64.png
magick hstwb-installer.png -resize 48x48 PNG32:hstwb-installer-48x48.png
:: simplified, pixel aligned versions for small sizes
magick -background none -density 96 +antialias hstwb-installer-16x16.svg PNG32:hstwb-installer-16x16.png
magick -background none -density 96 +antialias hstwb-installer-32x32.svg PNG32:hstwb-installer-32x32.png
pause
