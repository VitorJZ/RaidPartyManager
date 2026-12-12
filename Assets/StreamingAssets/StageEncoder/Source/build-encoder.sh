#!/bin/sh
# Build only the codecs, filters and file formats used by the in-game stage broadcast.
# Run from an empty build directory. SOURCE is the extracted FFmpeg 7.1.3 directory.
set -eu
target=$1
source_dir=$2
shift 2
case "$target" in
    mac-arm64) arch=aarch64; flags="--cc=clang -arch arm64";;
    mac-x64) arch=x86_64; flags="--cc=clang -arch x86_64";;
    win-x64) arch=x86_64;;
    *) exit 2;;
esac
case "$target" in
    mac-*) set -- "$flags" --enable-cross-compile --target-os=darwin --enable-videotoolbox --enable-encoder=h264_videotoolbox "$@";;
    win-*) set -- --enable-cross-compile --target-os=mingw32 --cross-prefix=x86_64-w64-mingw32- --enable-mediafoundation --enable-encoder=h264_mf "$@";;
esac
"$source_dir/configure" --arch="$arch" --disable-autodetect --disable-everything --disable-network \
    --disable-doc --disable-debug --disable-x86asm --disable-programs --enable-ffmpeg --disable-avdevice \
    --disable-postproc --enable-demuxer=avi --enable-decoder=rawvideo,pcm_s16le \
    --enable-encoder=aac --enable-muxer=hls,mp4 --enable-protocol=file,pipe,fd \
    --enable-filter=scale,format,aformat,aresample,buffer,buffersink,abuffer,abuffersink "$@"
case "$target" in win-x64) make -j8 ffmpeg.exe;; *) make -j8 ffmpeg;; esac
