# Salryn Cafe Transaction Invariants

Status: **Cafe M1A cash movement foundation lock**

This document extends the existing Salryn algorithm lock for Cafe-specific physical cash behavior. It does not replace the generic Salryn transaction rules.

## 1. Cash truth

Physical drawer history is represented by `cash_movements`.

For a cashier session:

```text
Expected Closing Cash
= Opening Cash
+ SUM(posted cash_movements.delta_cents)
```

M1A establishes the ledger. The cashier-session close/report projection is intentionally migrated to this formula in **Cafe M1B**, not in M1A.

## 2. Current checkout payment semantics

The current Salryn checkout model persists `Payment` rows as payment/tender allocations. For `PaymentMethod.Cash`, the persisted amount is cash tendered. `Sale.Change` is cash returned to the customer.

Therefore the physical drawer effect of a completed sale is:

```text
retained_cash_cents
= SUM(Cash payment amounts)
- Sale.Change
```

Examples:

```text
Sale total: 40500
Cash tender: 100500
Change:      60000
Drawer:     +40500
```

```text
Sale total: 10000
Cash:         6000
AR:           4000
Change:          0
Drawer:      +6000
```

```text
Sale total: 8000
AR:         8000
Drawer:        +0
```

Change greater than the persisted cash tender is invalid. The sale write boundary rejects that shape before posting a cash movement.

## 3. Atomicity

For a completed session sale, one SQLite transaction owns:

```text
sale
sale items
payments
cash movement, when retained cash is non-zero
stock movements
AR debit, when applicable
```

A failure in any later step rolls back earlier writes, including the cash movement.

No printer, PDF, SignalR, filesystem, or UI work belongs inside this transaction.

## 4. Exactly-once sale cash effect

A completed sale may have at most one `SaleCashReceipt` movement.

The database enforces this with a unique partial index on the sale reference and movement type. Existing sale/receipt uniqueness and host/remote checkout request idempotency remain the first line of retry protection.

A retry must never produce a second cash effect.

## 5. Append-only financial history

Posted cash movements cannot be updated or deleted.

Corrections are compensating entries:

```text
original movement
+
reversal movement
```

A reversal must:

- reference one original movement;
- be in the same cashier session;
- have exactly the opposite `delta_cents`;
- not reverse another reversal;
- be the only reversal for that original movement.

Database triggers and a unique reversal index enforce these rules.

## 6. Sale void behavior

The existing Salryn sale void is a full transaction reversal path for stock and, when applicable, unpaid AR. Cafe M1A extends the same transaction with a compensating cash movement when the original completed sale posted retained cash.

The original `SaleCashReceipt` remains unchanged. The void creates a `Reversal` movement with `reversal_of_movement_id` pointing to the original movement.

A non-cash/AR-only sale has no sale cash movement and therefore no cash reversal.

## 7. Historical migration policy

Migration 26 backfills **completed session sales** using persisted payment/change facts:

```text
SUM(Cash payments) - Sale.Change
```

Zero retained-cash sales are omitted because they have no physical drawer effect.

The migration aborts rather than guessing if any completed session sale implies negative retained cash.

Already-voided historical sales are not reconstructed as synthetic original-plus-reversal pairs in M1A. Their prior cash-refund timing/behavior was not explicitly represented by the old schema. Whether to reconstruct those pairs is a maintainer/accounting decision before release migration policy is frozen.

## 8. References and audit expectations

Every movement carries:

- cashier session;
- actor user;
- movement type;
- signed physical drawer delta;
- source reference type and ID;
- creation timestamp;
- optional reversal linkage and reason.

The cash ledger is financial evidence, not a replacement for the existing audit trail. Existing sale/void audit behavior must remain intact. Future cash-in, cash-out, AR cash collection, refund, and cashier-disbursement modules must write their own meaningful audit event while posting their cash movement through the owning transaction boundary.

## 9. Non-negotiable M1A rules

```text
AR is not cash.
Non-cash settlement is not drawer cash.
Change reduces retained cash.
One sale produces at most one original cash-receipt movement.
Cash history is append-only.
Corrections are compensating movements.
Cash movement posting is transactionally coupled to the financial source write.
UI-calculated cash truth is not authoritative.
M1A does not yet change cashier-session expected-cash projection; that belongs to M1B.
```
