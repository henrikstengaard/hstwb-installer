:: https://imagemagick.org/script/download.php#windows

set path=%PATH%;c:\Program Files\ImageMagick-7.1.1-Q16-HDRI
:: 16x16 and 32x32 use the simplified, pixel aligned versions
magick hstwb-installer-16x16.png hstwb-installer-32x32.png ( hstwb-installer.png -resize 48x48 ) ( hstwb-installer.png -resize 64x64 ) ( hstwb-installer.png -resize 96x96 ) ( hstwb-installer.png -resize 128x128 ) ( hstwb-installer.png -resize 256x256 ) -define png:format=png32 -compress zip hstwb-installer.ico
:: icon used by the powershell version of hstwb installer (launcher, install, wix and build release)
copy /y hstwb-installer.ico ..\..\hstwb_installer.ico
pause
