import globals from "globals";

/**
 * Light lint only — site.js is a large non-module SPA.
 * Avoid eslint:recommended flood; keep a few safety rules.
 */
export default [
  {
    ignores: [
      "**/node_modules/**",
      "**/*.min.js",
      "packaging/**",
      "tests/e2e/**",
      "src/Scribe.Server/wwwroot/js/scribe*.js",
    ],
  },
  {
    files: ["src/Scribe.Server/wwwroot/js/**/*.js"],
    languageOptions: {
      ecmaVersion: 2022,
      sourceType: "script",
      globals: {
        ...globals.browser,
      },
    },
    rules: {
      // Keep a few high-signal safety checks only (site.js is a large non-module SPA).
      "no-debugger": "error",
      "no-eval": "error",
      "no-with": "error",
      "no-new-func": "error",
    },
  },
];
