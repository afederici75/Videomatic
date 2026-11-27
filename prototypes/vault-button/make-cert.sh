#!/usr/bin/env bash
# PROTOTYPE, wipe me. A private certificate for the app's local network address.
#   ./make-cert.sh <IP address>
# The authority's key is deleted straight after signing, so nothing else can ever be signed
# with the certificate the devices are told to trust. It is also limited to this one address.
set -euo pipefail
ip=${1:?usage: make-cert.sh <IP address>}
cd "$(dirname "$0")"
mkdir -p cert
umask 077
ca_key=$(mktemp cert/ca-key.XXXXXX)
trap 'rm -f "$ca_key" cert/server.csr' EXIT

openssl req -x509 -newkey rsa:3072 -noenc -days 90 -keyout "$ca_key" -out cert/ca.crt \
  -subj "/CN=Videomatic prototype ($ip)" \
  -addext "basicConstraints=critical,CA:TRUE,pathlen:0" \
  -addext "keyUsage=critical,keyCertSign" \
  -addext "nameConstraints=critical,permitted;IP:$ip/255.255.255.255,permitted;DNS:videomatic.invalid" \
  2>/dev/null

openssl req -newkey rsa:2048 -noenc -keyout cert/server.key -out cert/server.csr \
  -subj "/CN=Videomatic prototype app" 2>/dev/null
openssl x509 -req -in cert/server.csr -CA cert/ca.crt -CAkey "$ca_key" -days 90 \
  -out cert/server.crt -extfile <(printf '%s\n' \
    "basicConstraints=critical,CA:FALSE" \
    "keyUsage=critical,digitalSignature,keyEncipherment" \
    "extendedKeyUsage=serverAuth" \
    "subjectAltName=IP:$ip") 2>/dev/null

openssl verify -CAfile cert/ca.crt -purpose sslserver -verify_ip "$ip" cert/server.crt
