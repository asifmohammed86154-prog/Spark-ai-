import { createApp, env } from "./app.js";

const app = createApp();

app.listen(env.port, "0.0.0.0", () => {
  console.log(`Infinity Games API listening on 0.0.0.0:${env.port}`);
});
