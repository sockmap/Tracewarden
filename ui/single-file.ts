import { createHash } from "node:crypto";
import type { Plugin } from "vite";

const dataSlot = '<script id="tracewarden-data" type="application/json"></script>';

export function singleFile(): Plugin {
  return {
    name: "tracewarden-single-file",
    apply: "build",
    enforce: "post",
    generateBundle(_, bundle) {
      const page = bundle["index.html"];
      if (page?.type !== "asset") {
        this.error("index.html was not produced");
      }

      let script = "";
      let styles = "";
      let markup = String(page.source);
      for (const [name, file] of Object.entries(bundle)) {
        if (file.type === "chunk") {
          script += file.code.replaceAll("</script", "<\\/script").replaceAll("<!--", "<\\!--");
          Reflect.deleteProperty(bundle, name);
        } else if (name.endsWith(".css")) {
          styles += String(file.source);
          Reflect.deleteProperty(bundle, name);
        } else if (name.endsWith(".svg")) {
          markup = markup.replaceAll(`/${name}`, `data:image/svg+xml;base64,${Buffer.from(file.source).toString("base64")}`);
          Reflect.deleteProperty(bundle, name);
        }
      }

      const digest = createHash("sha256").update(script).digest("base64");
      const policy = `default-src 'none'; script-src 'sha256-${digest}'; style-src 'unsafe-inline'; font-src data:; img-src data:; base-uri 'none'; form-action 'none'`;
      page.source = markup
        .replace(/\s*<script type="module"[^>]*><\/script>/g, "")
        .replace(/\s*<link rel="stylesheet"[^>]*>/g, "")
        .replace("<head>", () => `<head>\n    <meta http-equiv="Content-Security-Policy" content="${policy}" />`)
        .replace("</head>", () => `  <style>${styles}</style>\n  </head>`)
        .replace("</body>", () => `  ${dataSlot}\n    <script type="module">${script}</script>\n  </body>`);
    },
  };
}
