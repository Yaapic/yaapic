# HMAC sample plugin

A Lua plugin (`dev.yaapic.samples.hmac`, no permissions: it signs locally and never uses the network) that shows three
extension points:

- **Auth method `hmac`** (`main.lua`, function `signHmac`): fields `keyId` (text), `secret` (secret) and `algorithm`
  (`sha256` or `sha512`, default `sha256`). It adds `X-Date` (Unix milliseconds) and
  `Authorization: HMAC <keyId>:<base64 HMAC of "METHOD\nURL\nX-Date">`, keyed with the secret.
- **Importer `csvreq`** (`sniffCsv`, `importCsv`): reads a CSV file whose first line is `name,method,url`, one request per line
  (the URL is everything after the second comma). It is detected with certainty when the header matches.
- **Exporter `csvreq`** (`exportCsv`): writes the collection as that CSV format. Folders are flattened (with a warning) and
  commas in request names become spaces.

## Try it

A plugin folder is named after its id, so copy this folder under that name, then pack it:

```
cp -r samples/plugins/hmac-auth dev.yaapic.samples.hmac
yaapic-cli plugin pack dev.yaapic.samples.hmac
```

This writes `dev.yaapic.samples.hmac-1.0.0.yaapic-plugin`. In Yaapic open **Plugins**, choose **Install from file...** and pick
that file. Then pick **HMAC signature (HMAC sample)** in a request's Auth tab, or import a `.csv` file from the import dialog.
