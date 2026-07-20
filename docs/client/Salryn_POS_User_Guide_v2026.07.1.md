# Salryn POS User Guide v2026.07.1

Client and operator guide for daily Salryn POS use.

## Core idea

Salryn POS is an offline-ready Windows point-of-sale system for small stores. Daily checkout, inventory, receipts, sales history, reports, and backups do not require internet.

## What Salryn POS does

- Process store sales
- Track products and inventory
- Record stock-in and stock adjustments
- View sales history
- Save receipt files locally
- Reprint saved receipts
- Monitor daily, weekly, and monthly sales
- Export audit records
- Create and restore backups
- Add supported extra terminals for selected store workflows

## Recommended setup

### Single workstation

- Windows 10 or Windows 11, 64-bit
- Intel Core i3 6th gen or newer
- 8 GB RAM
- 128 GB SSD
- 1366 x 768 screen or better
- Stable power source

### Host plus additional terminal setup

- Windows 10 or Windows 11 host computer
- Intel Core i5 8th gen or newer
- 16 GB RAM
- 256 GB SSD
- Stable local network
- UPS recommended

## Product catalog

Use Product Catalog for product identity: name, barcode/SKU, unit, selling price, and product availability. Stock should change through checkout, stock-in, or audited stock adjustment actions.

## Inventory and stock movements

- Stock-in increases stock when inventory arrives.
- Adjustment add increases stock to correct count.
- Adjustment remove decreases stock to correct count, damaged goods, loss, or other reason.
- Checkout decreases stock only after sale completion.
- Reprint must not create a duplicate sale, payment, or stock movement.

## POS checkout

1. Open POS Checkout.
2. Confirm or open the shift if required.
3. Scan or search product.
4. Confirm cart quantity and total.
5. Enter cash paid.
6. Review checkout before confirming.
7. Confirm sale.
8. Save or print receipt depending on store setup.
9. Start a new sale only when ready.

## Backup and restore

Create backups before major changes, support work, or restore attempts. Verify backup before restore. Restore replaces the current local database.

## Additional terminal access

Additional Terminal Access allows another supported device on the same local network to access selected Salryn workflows. The Windows host computer remains the main store system.

## Current boundaries

Salryn POS Standard does not claim or include BIR accreditation, eSales readiness, official tax compliance, ESC/POS thermal printer support, cash drawer support, cutter support, hardware warranty, payment gateway integration, multi-branch cloud sync, or cloud activation requirement.

## Support

Contact: salryn.info@gmail.com

## Credits

Product: Salryn POS  
Publisher: Kirjane Labs

- Paul Gamayot - Business Lead
- Kirch Ivan Balite - Technology Lead
- Jesse Edwin Culas - Marketing Lead
- James Karl Tara - Business Development
- Osiris Kedigadash Palac - DevOps Lead

© 2026 Kirjane Labs. All rights reserved.
