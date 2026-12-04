# Composer for the product demonstration video (python + ffmpeg/libx264). Built by scripts/make-demo-video.*
FROM python:3.13-slim
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/*
WORKDIR /w
