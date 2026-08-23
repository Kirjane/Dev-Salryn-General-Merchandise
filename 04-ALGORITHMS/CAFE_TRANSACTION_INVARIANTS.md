# Salryn Cafe Transaction Invariants

Status: **Cafe M1A hardening lock**

This extends the existing Salryn algorithm lock for Cafe-specific physical cash behavior.

## 1. Cash truth

```text
Expected Closing Cash
= Opening Cash
+ SUM(cash_movements.delta_cents)
```

M1A establishes the ledger. The cashier-session report still uses its existing M1 projection until M1B is explicitly approved.

## 2. Sale retained cash

Persisted Cash payment rows are tender. `Sale.Change` is cash returned immediately.

```text
retained cash
= SUM(Cash payments)
- Sale.Change
```

Approved examples:

```text
₱405 sale / ₱1,005 tender / ₱600 change = +₱405
₱60 cash + ₱40 AR                         = +₱60
AR-only                                   = no cash movement
```

A completed session sale may post exactly one positive `SaleCashReceipt`.

The source sale must be `Completed`, and source sale cashier/session must match movement actor/session.

## 3. Session authority

The Core checkout open-session lookup remains useful preflight only.

The database is authoritative at write time:

```text
session-bound sale
    requires matching cashier_session_id
    requires cashier_session.user_id = cashier_user_id
    requires cashier_session.status = Open
```

Every NEW live cash movement also requires its cashier session to be `Open`.

This prevents session-close/checkout TOCTOU and prevents AR-only sales from bypassing the boundary merely because no cash receipt is generated.

## 4. Atomic sale cash posting

The final payment row is the persisted point where the complete tender set is known.

Inside the existing sale SQLite transaction:

```text
sale
sale items
payments
    final payment -> SaleCashReceipt trigger when retained cash > 0
stock movements
AR debit when applicable
commit
```

A downstream failure rolls back sale, payment, cash, stock, and AR work together.

Duplicate sale/request behavior cannot create a second `SaleCashReceipt`; the partial unique index on source sale ID is the database backstop.

## 5. AR collection Method semantics

The current Receivables contract does not define an enum or whitelist for collection `Method`.

Observed behavior:

```text
blank Method     -> persisted as "Cash"
nonblank Method  -> trimmed arbitrary text
current UI       -> always submits "Cash"
```

M1A therefore makes only normalized case-insensitive `Cash` a physical drawer method. No semantics are invented for other strings.

```text
Cash AR collection
    requires collector Open cashier session
    appends ReceivableCashCollection +amount
    same transaction as collection + AR Collection credit

non-Cash AR collection
    no drawer movement
    no M1A cashier-session requirement
```

Collection request idempotency remains authoritative. An idempotent retry returns the existing collection and does not post a second drawer movement.

## 6. Collection void is not a cash refund

`VoidCollectionAsync` is an accounting correction:

```text
mark collection voided
append CollectionReversal debit
restore receivable balance
```

M1A does not infer a physical drawer outflow from that accounting action.

If cash is physically paid back, a future explicit refund workflow must post `CashMovementType.CashRefund` to the active refunding drawer.

## 7. Sale Void is not a cash refund

Generic Sale Void remains responsible for:

```text
sale void state
stock reversal
applicable unpaid AR reversal
payment history preservation
receipt snapshot preservation
```

It does not create a cash-ledger `Reversal` or `CashRefund`.

A future combined `Void + Cash Refund` UX may orchestrate both operations atomically, but the refund cash movement must belong to the current drawer that physically pays the refund, never the original closed session.

## 8. Append-only corrections

Cash movements cannot be updated or deleted.

`CashMovementType.Reversal` is reserved for correcting a cash-ledger movement itself. It requires:

```text
one original movement
same cashier session
exact opposite delta
original is not itself a Reversal
at most one Reversal for that original
```

Ordinary customer refund semantics use `CashRefund`, not `Reversal`.

## 9. Historical migration policy

Migration 26 backfills historical `Completed` session sales before live-open-session enforcement is created.

```text
historical retained cash
= SUM(Cash payments) - Sale.Change
```

Negative retained-cash history aborts migration instead of being normalized.

Maintainer-approved rule: do not synthesize cash receipt/refund pairs for historical already-voided sales.

Historical AR Cash collections are not assigned to a drawer during migration because the pre-M1A collection schema contains no cashier-session ID. Do not infer one from timestamps.

## 10. Non-negotiable M1A rules

```text
AR is not cash.
Non-cash settlement is not drawer cash.
Change reduces retained cash.
Every new live cash movement belongs to an Open cashier session.
Every session-bound sale is revalidated at persistence time.
One sale has at most one original SaleCashReceipt.
Cash history is append-only.
Sale Void is not Physical Cash Refund.
Collection void is not automatically Physical Cash Refund.
Cash Refund belongs to the active refunding drawer.
Reversal corrects ledger evidence; it is not ordinary refund semantics.
M1A does not yet switch cashier-session reconciliation to ledger truth.
```
