# CustomerBot Vue

Vue 3 + TypeScript + Element Plus client. Pinia manages the session, Vue Router the routes, Axios HTTP, Zod validation, vue-i18n translations, VueUse utilities, dayjs dates, and ECharts the sample dashboard chart. for the existing ASP.NET Boilerplate backend.

```bash
npm install
cp .env.example .env
npm run dev
npm run typecheck
npm run build
```

Set `VITE_API_BASE_URL` to the backend origin. The backend must allow the Vue origin in CORS and the browser must trust its HTTPS certificate. The default development URL is http://localhost:8081.

## IIS deployment

For a standalone IIS site, install [IIS URL Rewrite](https://www.iis.net/downloads/microsoft/url-rewrite) and set `VITE_API_BASE_URL` to the production API origin before building. Deploy the contents of `dist` to the site root, including `web.config` next to `index.html`. If the site already has a configuration file, merge the rewrite and cache settings from `public/web.config` into it.

IIS caches files under `assets/` for one year. Reserve that directory for Vite's hashed filenames. Keep the entry HTML and navigation JSON outside it so browsers revalidate them after a release.

Verify that opening and refreshing `/account/login?redirect=/app` returns the Vue entry page with the query intact. Missing assets such as `/assets/missing.js` should still return 404.

Run `pnpm build` followed by `node tests/loading.mjs` to check the production build in Edge with simulated backend responses. The test covers login, workspace loading, charts near the viewport and the first VXE table.

## Verification against a local stand-in

The real backend and database are still required for integration verification. A limited, stateful Postman stand-in based on the Angular service proxies and server DTOs supports the browser smoke test:

```powershell
postman simulation run postman/simulations/customerbot.sim.yaml --port 5100
# In a second terminal:
$env:VITE_API_BASE_URL='http://localhost:5100/api'
npm run dev -- --port 8082
# In a third terminal (set BROWSER_PATH if Edge is installed elsewhere):
node tests/smoke.mjs
node tests/settings.mjs
node tests/system-settings.mjs
node tests/chat-friends.mjs
```

The stand-in does not implement SignalR or prove real authentication, permission enforcement, database behavior, or every validation rule. Its assumptions are documented in `postman/simulations/customerbot.context.yaml`.

## System settings

Administrators open `/app/system-settings` from System management. Host and tenant accounts use their respective ABP settings services. Each tenant starts with automatic image verification and its own empty SMTP configuration. Automatic mode requests a five-character code after two failed attempts in 15 minutes. The code expires in two minutes and clicking the image replaces it.

Configure the backend with `Redis__Enabled=true`, `Redis__ConnectionString` and `Redis__DatabaseId` for shared ABP caching. Use a dedicated Redis database. Local development can also use `aspnet-core/src/CustomerBot.Web.Host/appsettings.Local.json` under the `Redis` section. This file is ignored by Git and excluded from publishing. With Redis disabled, the login counters and codes reside in process memory. Debug builds disable email delivery.

## Personal settings

Buyers and suppliers can open `/app/settings` from the top-right account menu. Each section has its own URL, for example `/app/settings?section=tables`. The workspace keeps a single settings tab. Browser history, reload and links retain the current section. An unknown or inaccessible section opens Appearance.

| Section | Controls |
| --- | --- |
| `appearance` | Six palettes, automatic dark appearance, language, top bar palette shortcut and fullscreen when supported. The palette list lives in `src/store/theme.ts` and colors in `src/styles/palettes.css`. |
| `workspace` | Authorized start page, sidebar, menu behavior, fixed header, breadcrumbs, tab bar, tab restoration, footer, charts and workflow guide. Explicit links take precedence over the start page. |
| `tables` | Page size for new management and procurement lists, filter and sort restoration for management and catalog lists, row spacing, alternate rows and selection highlighting. Saved list state takes precedence over the default size. |
| `business` | Visible to users who can create inquiries, products, suppliers or quotes. Defaults prefill new forms. Deadline and validity days accept 0–3650 with 0 leaving the date blank. |
| `notifications` | Account subscriptions, inbox badge, pop-ups and duration, browser notifications and message previews. The browser can require permission for desktop notifications. |
| `chat` | Send shortcut, contact order, unread badge, image loading and time separators. |
| `account` | Account details, optional Gravatar and password change. Passwords require explicit submission. The existing `/app/update-password` route stays available. |

Deploy the Vue app and ASP.NET services together. `NotificationPreferences/GetSettings` lists available subscriptions. `NotificationPreferences/SaveSettings` accepts partial updates. `Session/ChangeGravatarPreference` checks the organization policy and permits opting out. Language and password use the existing account services.

The account theme uses `App.UiTheme` and `Configuration/ChangeUiTheme`. The server default is red. A failed save restores the previous palette. Unknown theme IDs display classic blue. Older installations without the setting use browser storage.

Browser preferences and business defaults are scoped by tenant and user, except for the existing device-wide sidebar settings. Tab snapshots belong to the current browser tab. Disabling restoration deletes its saved snapshot and keeps open pages intact. Fullscreen lasts for the current document. Application and tenant policies remain administrator-controlled.

## Source structure

- `src/views`: pages and their dialogs grouped by feature, with TypeScript and CSS inside each Vue single-file component. File names use lowercase kebab-case.
- `src/api`: HTTP client and backend service interfaces.
- `src/components`: reusable UI components.
- `src/layout`: application shell.
- `src/store`, `src/router`, `src/locales`, `src/composables` and `src/services`: shared state, navigation, translations, reusable logic, and services.

## Mock navigation

The app fetches `/mock/navigation.json` at startup. Edit `public/mock/navigation.json` to change menu order, labels, nesting, or business route paths. A page with `"menu": false` stays routable without appearing in the sidebar. The `page` key maps to a frontend component and its existing permission in `src/router/navigation.ts`. To connect a real endpoint, replace the request in `src/api/navigation.ts` with the backend call using the same response schema.
