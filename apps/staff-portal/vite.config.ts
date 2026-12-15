import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 3001,
    proxy: {
      "/api": {
        target: "http://127.0.0.1:5050",
        changeOrigin: true,
        secure: false,
        configure: (proxy) => {
          proxy.on("error", (_err, _req, res) => {
            if ("writeHead" in res && !res.headersSent) {
              res.writeHead(503, { "Content-Type": "application/json" });
              res.end(
                JSON.stringify({
                  status: "BackendUnavailable",
                  message:
                    "Backend server at http://127.0.0.1:5050 is unreachable. Ensure the .NET API is running via 'pnpm backend:run'.",
                })
              );
            }
          });
        },
      },
    },
  },
});
