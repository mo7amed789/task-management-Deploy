# Payment Security Plan

## Status

Test-mode verified end to end — server-side checkout, idempotent creation, HMAC-verified webhook fulfillment, payment status polling, audit events, and admin-only refunds are implemented, and one real Paymob test-mode payment completed against the sandbox: the Intention API returned a hosted checkout, the card was authorised through the 3DS emulator, the signed webhook reached the API, and the payment moved `Pending → Paid` while the Pro subscription was created/extended.

Rate limiting and the admin refund screen are now in place and verified against Paymob test mode: `POST /Payments` allows 5 requests per minute per user (429 afterwards), `Auth/login`, `Auth/register` and `Auth/refresh` allow 10 per minute per IP, `GET /Payments` is admin-only (403 for normal users), and an admin refund driven from the UI moved the payment to `Refunded`, cancelled the linked subscription, and recorded an audit event with the admin as actor.

Remaining before live: live Paymob keys and integration ID, and a stable public `Payments:PublicBaseUrl` (the local run used a temporary Cloudflare quick tunnel, which is not production-worthy) with the webhook URL registered on the live integration.

## Date

2026-12-01

## Configuration

Local settings live in the gitignored `Task Management API/appsettings.json`:

- `Paymob:SecretKey` — Paymob secret key (server only, never sent to the browser)
- `Paymob:PublicKey` — Paymob public key used to build the hosted checkout URL
- `Paymob:IntegrationId` — numeric payment integration ID
- `Paymob:HmacSecret` — HMAC secret used to verify callbacks
- `Paymob:BaseUrl` — defaults to `https://accept.paymob.com`
- `Paymob:CheckoutBaseUrl` — defaults to `https://eg.checkout.paymob.com`
- `Paymob:BillingPhoneNumber` — billing phone fallback until phone collection is added
- `Payments:PublicBaseUrl` — publicly reachable API origin used for the webhook URL (must be a real public HTTPS host; a temporary tunnel is fine only for local sandbox tests)
- `Payments:FrontendBaseUrl` — frontend origin used for the post-payment redirect
- `Payments:SubscriptionDurationDays` — default `30`
- `RateLimiting:PaymentsPerMinute` — optional, default `5` per user
- `RateLimiting:AuthPerMinute` — optional, default `10` per IP

The Pro price is seeded at `19900` minor units (199 EGP) per 30-day period and can be changed in `AppDbContext`.

## Scope

This document defines the security and integration contract for adding online payments to the Task Management API and its frontend.

The initial provider assumption is Paymob in Egypt, using a hosted checkout experience and the current Intention API. The provider may change later, but the internal payment contract must remain provider-neutral.

## Security objectives

- Never store card numbers, CVV, PINs, or wallet passwords.
- Never trust payment status, amount, or user identity supplied by the browser.
- Accept a payment as successful only after a verified provider callback.
- Process callbacks idempotently so retries cannot create duplicate access or charges.
- Keep provider secrets out of source control, frontend bundles, logs, and mobile binaries.
- Make refunds and other money-moving actions explicitly authorized and auditable.
- Preserve an auditable history of payment attempts and state transitions.

## Architecture decision

Use a server-controlled payment flow:

```text
Frontend
    |
    | create payment request
    v
Backend API -----> Paymob Intention API
    |                       |
    | checkout URL          | hosted checkout
    v                       v
Frontend <------------- Customer
    ^
    | status polling / refresh
    |
Paymob webhook -------> Backend API -------> Database
```

The frontend may start checkout and display the result, but it must not decide that a payment succeeded. The verified webhook is the source of truth.

Paymob documents hosted checkout, callbacks, and HMAC verification as part of its current integration path:

- https://developers.paymob.com/paymob-docs/integration-paths/apis
- https://developers.paymob.com/paymob-docs/intention-apis/create-intention
- https://developers.paymob.com/paymob-docs/developers/webhook-callbacks-and-hmac/hmac

## Trust boundaries and threats

| Boundary | Main threats | Required controls |
|---|---|---|
| Browser → API | Price tampering, IDOR, replay, duplicate requests | Server-side price lookup, authorization, validation, idempotency |
| API → Paymob | Secret leakage, wrong amount, incorrect correlation | Server-only credentials, provider adapter, immutable internal order reference |
| Paymob → webhook | Forged or modified callback, replay | HTTPS, HMAC verification, timing-safe comparison, unique transaction constraint |
| Webhook → database | Duplicate fulfillment, invalid state transitions | Atomic transaction, compare-and-set state transition, audit event |
| Admin → refund endpoint | Unauthorized money movement | Admin policy, step-up authentication where available, audit log, rate limit |
| Logs/monitoring | Token or PII disclosure | Structured redacted logs and retention policy |

## Payment data model

Create a `Payments` table with at least:

- `Id`
- `UserId`
- `OrderId` or `SubscriptionId`
- `AmountMinor` — integer amount in the smallest currency unit, never floating point
- `Currency` — initially `EGP`
- `Status` — `Pending`, `Paid`, `Failed`, `Cancelled`, `Refunded`
- `Provider` — initially `Paymob`
- `ProviderOrderId`
- `ProviderTransactionId`
- `IdempotencyKey`
- `FailureCode` — non-sensitive provider failure code
- `CreatedAt`, `PaidAt`, `RefundedAt`

Required database constraints:

- Unique `IdempotencyKey` per payment intent.
- Unique `ProviderTransactionId` when present.
- Unique internal `OrderId` for the business action being purchased, unless multiple attempts are explicitly supported.
- Foreign key from payment to the owning user/order.
- Immutable amount and currency after the payment intent is created.

If multiple attempts are allowed for one order, use a separate `PaymentAttempts` table. Do not use the provider order ID as the only internal identity.

## API contract

The first version should expose these endpoints:

### Create payment

`POST /api/payments`

Rules:

- Requires authentication.
- Accepts only an internal product/order identifier.
- Does not accept a trusted amount from the client.
- Requires an `Idempotency-Key` header.
- Calculates the amount from the database.
- Creates a `Pending` record before calling Paymob.
- Returns a hosted checkout URL and the internal payment ID.
- Never returns provider secret keys.

### Get payment status

`GET /api/payments/{id}`

Rules:

- Requires authentication.
- The user may view only their own payment.
- Admin access must be explicit and audited.
- Returns the internal status, not sensitive provider payloads.

### Provider webhook

`POST /api/payments/webhook/paymob`

Rules:

- Publicly reachable only because Paymob must call it.
- HTTPS only.
- Verifies HMAC before reading the callback as trusted.
- Rejects invalid signatures with no database state change.
- Validates provider transaction ID, internal order reference, amount, currency, and success flags.
- Uses a unique transaction constraint and an atomic transaction to prevent duplicate processing.
- Returns a 2xx response only after safely recording/processing the event.
- Does not expose internal errors or secrets in its response.

### Refund

`POST /api/payments/{id}/refund`

Rules:

- Admin-only.
- Validates that the payment is refundable and has not already been refunded.
- Uses a separate idempotency key.
- Records the refund request and provider result.
- Requires an audit event containing actor, payment ID, amount, reason, and outcome.

## State machine

Allowed transitions:

```text
Pending  -> Paid
Pending  -> Failed
Pending  -> Cancelled
Paid     -> Refunded
```

Invalid transitions must be rejected. A successful browser redirect must never transition `Pending` to `Paid` by itself.

## Idempotency and replay protection

For payment creation:

1. Read the client-provided idempotency key.
2. Insert it under a unique database constraint with the request hash and `InProgress` state.
3. If the key already exists with a different request hash, return a validation error.
4. If the key already succeeded, replay the original safe response.
5. If it is still in progress, return `409 Conflict` or a pending response.
6. Store the final result after the provider request is resolved.

For webhooks:

- Deduplicate by provider transaction ID/event identity.
- Treat repeated identical callbacks as harmless.
- Do not allow an old callback to move a payment backward from `Paid` to `Pending`.

## Secrets management

Production secrets must be injected by the hosting environment or a secrets manager:

- Paymob Secret/API key
- Paymob HMAC secret
- Integration IDs
- Database connection string
- JWT signing secret

Rules:

- Commit only `.env.example` placeholders.
- Never put secrets in frontend environment variables unless the provider explicitly documents that a key is public.
- Rotate any credential that has previously appeared in Git, logs, screenshots, or chat.
- Redact Authorization headers, cookies, refresh tokens, provider keys, and webhook payload fields in logs.
- Add secret scanning to CI before merge.

## Authentication and authorization prerequisites

Before enabling live payments:

- Do not keep access/refresh tokens in browser `localStorage`; use secure HttpOnly cookies or an equivalent protected session design.
- Enforce authorization server-side for every payment and order lookup.
- Use CSRF protection if cookie authentication is used.
- Rate-limit login, payment creation, webhook abuse, and refund endpoints.
- Require re-authentication or step-up authentication for high-risk admin refunds when supported by the deployment.

## Webhook security checklist

- [ ] Endpoint uses HTTPS.
- [ ] HMAC secret comes from server configuration.
- [ ] HMAC is calculated according to Paymob's documented field order and algorithm.
- [ ] Signature comparison is timing-safe.
- [ ] Invalid HMAC causes no state change.
- [ ] Payload shape and field types are validated.
- [ ] Amount and currency are compared to the internal payment record.
- [ ] Provider transaction/event identity has a unique constraint.
- [ ] Processing is atomic and safe to retry.
- [ ] Logs do not contain secrets or full payment details.
- [ ] The endpoint returns a controlled response for malformed input.

## Testing plan

### Functional tests

- Successful card payment.
- Failed payment.
- Cancelled checkout.
- Expired checkout.
- Payment status polling before and after the webhook.
- Refund success and refund failure.

### Security tests

- Client changes the amount.
- Client changes the order/user ID.
- Client reads another user's payment.
- Duplicate payment request with the same idempotency key.
- Same idempotency key with a different body.
- Duplicate webhook.
- Invalid HMAC.
- Replayed old webhook.
- Webhook amount mismatch.
- Unauthorized refund.
- Log inspection for tokens and card data.
- Secret scan of the Git history and CI artifacts.

### Failure and recovery tests

- Provider timeout after the request may have succeeded.
- API crash during webhook processing.
- Database deadlock or transient failure.
- Webhook delivery retry.
- Reconciliation of provider transactions against local records.

## Observability and reconciliation

Record safe, searchable events for:

- Payment intent created.
- Checkout URL issued.
- Webhook received.
- Webhook rejected.
- Payment state changed.
- Refund requested/completed.

Every event should include a correlation ID and internal payment ID. Never log full tokens, card data, HMAC secrets, or raw Authorization headers.

At least once per day, reconcile provider transactions with local `Payments` records and flag mismatches for manual review. Payment systems must support an `Unknown` operational outcome when a provider timeout prevents certainty; the system must reconcile it rather than blindly retrying a charge.

## Deployment gates

Live payments are blocked until all of the following are true:

- [ ] HTTPS and trusted domain are active.
- [ ] Production secrets are injected outside Git.
- [ ] Database migrations are backed up and tested.
- [ ] HMAC webhook verification is tested with valid and invalid callbacks.
- [ ] Idempotency and duplicate webhook tests pass.
- [ ] Authorization tests pass for user and admin paths.
- [ ] Logs and monitoring are configured with redaction.
- [ ] Refund policy and support process are documented.
- [ ] Provider sandbox tests pass.
- [ ] A rollback and reconciliation procedure exists.

## Implementation order

1. Review and approve this document.
2. Fix session/token storage and production secret handling.
3. Add payment schema and state constraints.
4. Add the provider-neutral payment service boundary.
5. Implement payment creation with idempotency.
6. Implement hosted checkout redirect.
7. Implement and test the HMAC-verified webhook.
8. Add status display and safe failure handling in the frontend.
9. Add refund authorization and audit logging.
10. Run security, failure, and reconciliation tests in Sandbox.
11. Configure Live credentials only after all deployment gates pass.

## Decision record

### Chosen

Server-controlled hosted checkout with webhook-based confirmation and provider-neutral internal payment records.

### Alternatives not chosen initially

- Collecting card details directly in the application: rejected because it increases PCI and breach scope.
- Trusting browser redirect parameters: rejected because the browser is not an authoritative payment source.
- Storing only a boolean `IsPaid`: rejected because it cannot represent retries, failures, refunds, reconciliation, or audit history.
- Calling the provider directly from the frontend with secret credentials: rejected because secrets would be exposed.
