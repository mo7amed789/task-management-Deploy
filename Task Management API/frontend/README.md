# TaskFlow local frontend

## Run locally

```powershell
cd "Task Management API\frontend"
Copy-Item .env.example .env
npm install
npm run dev
```

The frontend uses `VITE_API_BASE_URL` and defaults to `http://localhost:3000`. Start the NestJS API separately with `npm run start:dev` from `nest-migration`.

## Deploy on Vercel

Import this `frontend` folder as the Vercel project root. Vercel detects Vite automatically.

- Build command: `npm run build`
- Output directory: `dist`
- Install command: `npm install`
- Add the environment variable `VITE_API_BASE_URL` with the public NestJS API URL before deploying.

The included `vercel.json` keeps client-side routes working after refresh. The API must allow the Vercel domain in its CORS configuration.
