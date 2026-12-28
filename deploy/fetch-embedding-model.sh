#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Fetches the embedding model of Ratio (ibm-granite/granite-embedding-97m-multilingual-r2, Apache-2.0) from Hugging Face at a pinned
# revision, with its licence text, and accepts the files only with the pinned SHA-256 sums. Ratio itself never downloads anything:
# an administrator or a build runs this once (docs/server.md). Files that are there with the right sum are not fetched again.
#
# Usage: fetch-embedding-model.sh <model folder>   (the folder Ratio is pointed at, Memory__Embedding__ModelDirectory)

set -euo pipefail
umask 022

readonly name=granite-embedding-97m-multilingual-r2
readonly revision=d0638e6c9b1f30388df3fd3187951b547c422883
readonly source="https://huggingface.co/ibm-granite/$name/resolve/$revision"
readonly files=(
  "onnx/model.onnx 68e592b160673d30250824c1116bc6ab33f70efb22b97c9e1d7ce1e69c1c9d70"
  "tokenizer.json 4f2842d568e2724370aec203652a42ac783c7937f8347a1a2cc7506d71f1582f"
  "LICENSE cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30"
)

target="${1:?model folder}"
mkdir -p "$target"

right() { [[ -f "$1" ]] && echo "$2  $1" | sha256sum --check --status; }

download() { # <path in the repository> <file to write>
  curl --fail --silent --show-error --location --proto '=https' --retry 3 --output "$2" "$source/$1"
}

for entry in "${files[@]}"; do
  read -r path sum <<< "$entry"
  file="$target/$path"
  right "$file" "$sum" && continue
  mkdir -p "$(dirname "$file")"
  download "$path" "$file.part"
  if ! right "$file.part" "$sum"; then
    rm -f "$file.part"
    echo "$path does not have the pinned SHA-256; nothing was kept." >&2
    exit 1
  fi
  mv "$file.part" "$file"
done

chmod -R a+rX,go-w "$target"
echo "The embedding model is in $target."
