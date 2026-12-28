# Online shop: database design

The shop has its own part ("schema") of Book Studio's PostgreSQL database, called `shop`, with its own EF Core context (`ShopDbContext`) and
its own migrations in `src/BookStudio.Infrastructure/Shop/Migrations`. Book Studio's tables are not changed. The shop only reads them.

## Rules that hold it together

- **Money** is `numeric`, in rupees, never a floating number. Prices include tax. Razorpay gets paise.
- **Stock can't go wrong**: the database itself refuses negative stock and more reserved pieces than there are (`CK_Stock_OnHand`, `CK_Stock_Reserved`).
- **One of each**: unique indexes stop a second order from the same tap (`Orders.RequestKey`), a payment that counts twice
  (`Payments.ProviderPaymentId`), a webhook worked on twice (`WebhookEvents.Source + EventId`), two products for one book (`Products.BookId`),
  a second invoice for an order, and two shelves holding the same reservation.
- **Order of locks**: coupon, then order, then stock. Work that touches several always takes them in this order, so two buyers never block each other for good.
- **Orders keep copies**: name, price, tax, address and file are copied to the order. Changing, hiding or archiving a product, or unpublishing a book, changes no order.
- **Nothing sold is deleted**: products are archived (`DeletedAt`). An account can be deleted; its orders stay without it.
- **Times** are UTC. The screens show Indian time.

## How the main tables hang together

```mermaid
erDiagram
  Categories ||--o{ Products : holds
  Products ||--o{ Variants : "comes as"
  Products ||--o{ ProductImages : shows
  BookOffers |o--o| Products : "becomes"
  Variants ||--o{ Stock : "lies in"
  Warehouses ||--o{ Stock : keeps
  Variants ||--o{ StockMoves : "changes by"
  Users |o--o{ Orders : places
  Orders ||--|{ OrderItems : has
  Orders ||--o{ Reservations : keeps
  Orders ||--o{ Payments : "paid by"
  Payments ||--o{ Refunds : "given back by"
  Orders ||--o{ Shipments : "sent as"
  Shipments ||--o{ ShipmentEvents : "followed by"
  Orders ||--o{ Invoices : papers
  Coupons ||--o{ CouponUses : "used in"
  Suppliers ||--o{ PurchaseOrders : gets
  PurchaseOrders ||--o{ GoodsReceipts : arrives
  Users }o--o{ Roles : has
  Roles ||--o{ RolePermissions : may
```

## Migrations

The web app brings the database up to date when it starts. The first migration, `OnlineShop`, only adds new tables in a new schema, so the
previous release keeps working if a deploy is rolled back. Later migrations must also only add. To make one:

```bash
dotnet ef migrations add Name --context ShopDbContext --project src/BookStudio.Infrastructure --startup-project src/BookStudio.Web --output-dir Shop/Migrations
```

## Every table

A `?` after the type means the value may be empty.

### Audit

Who changed what.

`Id` uuid, `At` timestamp with time zone, `By` character varying(300), `Action` character varying(300), `Target` character varying(300), `Details` character varying(2000)?, `Ip` character varying(300)?

### Categories

Shelves and their sub-shelves.

`Id` uuid, `Name` character varying(300), `Slug` character varying(300), `Description` character varying(300)?, `ParentId` uuid?, `Sort` integer, `Active` boolean

### Coupons

Codes and automatic promotions.

`Id` uuid, `Code` character varying(300), `Name` character varying(300), `Automatic` boolean, `Kind` character varying(40), `Value` numeric(14,2), `MinimumCart` numeric(14,2), `MaximumDiscount` numeric(14,2)?, `StartsAt` timestamp with time zone?, `EndsAt` timestamp with time zone?, `UsageLimit` integer?, `PerCustomerLimit` integer?, `FirstOrderOnly` boolean, `CustomerEmail` character varying(300)?, `Active` boolean, `CreatedAt` timestamp with time zone

### Emails

Outgoing emails, waiting or sent.

`Id` uuid, `To` character varying(300), `Template` character varying(300), `Subject` character varying(300), `Html` text, `Private` boolean, `Status` character varying(40), `Attempts` integer, `Error` character varying(500)?, `OrderId` uuid?, `CreatedAt` timestamp with time zone, `NextTryAt` timestamp with time zone, `SentAt` timestamp with time zone?

### EmailTemplates

Changed email texts.

`Key` character varying(300), `Subject` character varying(300), `Body` text, `Enabled` boolean

### Enquiries

Gift packs, questions and requests.

`Id` uuid, `Number` character varying(300), `Kind` character varying(300), `Name` character varying(300), `Contact` character varying(300), `Text` character varying(2000), `DetailsJson` text, `WantsNews` boolean, `Status` character varying(40), `Answer` character varying(2000)?, `Note` character varying(2000)?, `OrderId` uuid?, `CreatedAt` timestamp with time zone

### Integrations

Connections. Secrets encrypted.

`Key` character varying(300), `Enabled` boolean, `Live` boolean, `SettingsJson` text, `ProtectedSecrets` text?, `LastOkAt` timestamp with time zone?, `LastErrorAt` timestamp with time zone?, `LastError` character varying(500)?, `LastWebhookAt` timestamp with time zone?, `UpdatedAt` timestamp with time zone

### Notices

Things for the team to look at.

`Id` uuid, `Kind` character varying(300), `Message` character varying(500), `Link` character varying(300)?, `At` timestamp with time zone, `ReadAt` timestamp with time zone?

### NumberSeries

The next invoice number per year, without gaps.

`Key` character varying(300), `Last` integer

### Roles

Team roles.

`Id` character varying(300), `Name` character varying(256)?, `NormalizedName` character varying(256)?, `ConcurrencyStamp` character varying(300)?

### Settings

Store settings as JSON.

`Key` character varying(300), `Json` text, `UpdatedAt` timestamp with time zone

### Towns

The master list behind the admin's address dropdowns. No other table points to it: addresses keep the name as text.

`Id` uuid, `StateCode` character varying(300), `Name` character varying(300), `Areas` jsonb? (name and PIN code of each area)

Unique: `StateCode`, `Name`.

### Suppliers

Who we buy from.

`Id` uuid, `Name` character varying(300), `ContactName` character varying(300), `Phone` character varying(300), `Email` character varying(300), `Address` character varying(300), `Gstin` character varying(300)?, `Notes` text?, `Active` boolean

### TaxCategories

HSN code and GST rate, typed by the owner.

`Id` uuid, `Name` character varying(300), `HsnCode` character varying(300), `RatePercent` numeric(6,3), `Active` boolean

### Users

Customers and team members (ASP.NET Identity). `IsStaff` opens the admin portal, `Blocked` closes the account.

`Id` character varying(300), `DisplayName` character varying(300), `PictureUrl` character varying(1000)?, `IsStaff` boolean, `Blocked` boolean, `CreatedAt` timestamp with time zone, `LastSignInAt` timestamp with time zone?, `UserName` character varying(256)?, `NormalizedUserName` character varying(256)?, `Email` character varying(256)?, `NormalizedEmail` character varying(256)?, `EmailConfirmed` boolean, `PasswordHash` text?, `SecurityStamp` character varying(300)?, `ConcurrencyStamp` character varying(300)?, `PhoneNumber` character varying(300)?, `PhoneNumberConfirmed` boolean, `TwoFactorEnabled` boolean, `LockoutEnd` timestamp with time zone?, `LockoutEnabled` boolean, `AccessFailedCount` integer

### Warehouses

Places with stock.

`Id` uuid, `Name` character varying(300), `Code` character varying(300), `ContactName` character varying(300), `Phone` character varying(300), `Address` character varying(300), `City` character varying(300), `State` character varying(300), `Pin` character varying(300), `ShiprocketPickup` character varying(300)?, `DelhiveryPickup` character varying(300)?, `Active` boolean, `IsDefault` boolean

### WebhookEvents

Messages from Razorpay and couriers, once each, encrypted, emptied after 90 days.

`Id` uuid, `Source` character varying(300), `EventId` character varying(300), `Type` character varying(300), `ProtectedPayload` text, `Status` character varying(40), `Attempts` integer, `Error` character varying(500)?, `ReceivedAt` timestamp with time zone, `ProcessedAt` timestamp with time zone?

### RolePermissions

What a role may do.

`Id` integer, `RoleId` character varying(300), `ClaimType` character varying(300)?, `ClaimValue` character varying(300)?

### Products

What the shop sells. `BookId` points at a Book Studio book.

`Id` uuid, `Type` character varying(40), `Name` character varying(300), `Slug` character varying(300), `ShortDescription` character varying(500), `Description` text, `CategoryId` uuid, `Brand` character varying(300)?, `TaxCategoryId` uuid?, `BookId` uuid?, `Status` character varying(40), `AgeRange` character varying(300)?, `Language` character varying(300)?, `Theme` character varying(300)?, `AiDisclosure` text?, `SeoTitle` character varying(300)?, `SeoDescription` character varying(300)?, `CreatedAt` timestamp with time zone, `UpdatedAt` timestamp with time zone, `DeletedAt` timestamp with time zone?

### Addresses

Saved addresses.

`Id` uuid, `UserId` character varying(300), `Label` character varying(300), `Address_Name` character varying(300), `Address_Phone` character varying(300), `Address_Line1` character varying(300), `Address_Line2` character varying(300), `Address_City` character varying(300), `Address_StateCode` character varying(300), `Address_Pin` character varying(300), `IsDefault` boolean

### ExternalLogins

Linked Google accounts, by Google's fixed number.

`LoginProvider` character varying(300), `ProviderKey` character varying(300), `ProviderDisplayName` character varying(300)?, `UserId` character varying(300)

### Orders

Orders with a copy of the address and all sums.

`Id` uuid, `Number` character varying(300), `UserId` character varying(300)?, `Email` character varying(300), `Address_Name` character varying(300), `Address_Phone` character varying(300), `Address_Line1` character varying(300), `Address_Line2` character varying(300), `Address_City` character varying(300), `Address_StateCode` character varying(300), `Address_Pin` character varying(300), `BuyerGstin` character varying(300)?, `Status` character varying(40), `CancelReason` character varying(300)?, `Subtotal` numeric(14,2), `Discount` numeric(14,2), `Shipping` numeric(14,2), `ShippingTax` numeric(14,2), `Tax` numeric(14,2), `Total` numeric(14,2), `Paid` numeric(14,2), `Refunded` numeric(14,2), `CouponId` uuid?, `CouponCode` character varying(300)?, `ShippingOption` character varying(300)?, `RequestKey` character varying(300)?, `CustomerNote` character varying(1000)?, `EnquiryId` uuid?, `CreatedAt` timestamp with time zone, `ConfirmedAt` timestamp with time zone?, `DeliveredAt` timestamp with time zone?, `ExpiresAt` timestamp with time zone

### UserClaims

Identity's own table, unused.

`Id` integer, `UserId` character varying(300), `ClaimType` character varying(300)?, `ClaimValue` character varying(300)?

### UserRoles

Who has which role.

`UserId` character varying(300), `RoleId` character varying(300)

### UserTokens

Authenticator keys.

`UserId` character varying(300), `LoginProvider` character varying(300), `Name` character varying(300), `Value` text?

### PurchaseOrders

Orders to suppliers.

`Id` uuid, `Number` character varying(300), `SupplierId` uuid, `WarehouseId` uuid, `Status` character varying(40), `ExpectedOn` date?, `Notes` character varying(2000)?, `CreatedBy` character varying(300), `CreatedAt` timestamp with time zone

### WarehouseLocation

Shelves in a warehouse.

`Id` uuid, `WarehouseId` uuid, `Code` character varying(300), `Name` character varying(300)

### BookOffers

Books past Gate 3 and the admin's decision.

`BookId` uuid, `Title` character varying(300), `Subtitle` character varying(300)?, `BookType` character varying(300), `BookStatus` character varying(300), `Language` character varying(300), `AgeRange` character varying(300), `VersionNumber` integer, `Decision` character varying(40), `DecisionNote` character varying(300)?, `DecidedBy` character varying(300)?, `DecidedAt` timestamp with time zone?, `ProductId` uuid?, `ApprovedVersion` integer?, `Published` boolean, `SyncError` character varying(300)?, `FirstSeenAt` timestamp with time zone, `SyncedAt` timestamp with time zone

### ProductImages

Pictures (WebP), first one on the shelf.

`Id` uuid, `ProductId` uuid, `Url` character varying(300), `Alt` character varying(300), `Sort` integer

### Reviews

Reviews of bought products, hidden until checked.

`Id` uuid, `ProductId` uuid, `UserId` character varying(300), `OrderId` uuid, `AuthorName` character varying(300), `Stars` integer, `Text` character varying(2000), `Reply` character varying(2000)?, `Status` character varying(40), `CreatedAt` timestamp with time zone

### Variants

The kinds of a product: price, SKU, size, weight, file.

`Id` uuid, `ProductId` uuid, `Name` character varying(300), `Sku` character varying(300), `Isbn` character varying(300)?, `Price` numeric(14,2), `SalePrice` numeric(14,2)?, `CostPrice` numeric(14,2)?, `PricingJson` text?, `WeightGrams` integer, `LengthCm` numeric(14,2), `WidthCm` numeric(14,2), `HeightCm` numeric(14,2), `IsDigital` boolean, `DigitalFile` character varying(300)?, `Active` boolean, `LowStockAt` integer, `Sort` integer

### WishlistItems

Wishlists.

`UserId` character varying(300), `ProductId` uuid, `AddedAt` timestamp with time zone

### CouponUses

Which order used which coupon.

`Id` uuid, `CouponId` uuid, `OrderId` uuid, `Email` character varying(300), `Cancelled` boolean, `At` timestamp with time zone

### Invoices

Invoices and credit notes, kept as they were issued.

`Id` uuid, `Kind` character varying(40), `Number` character varying(300), `OrderId` uuid, `RefundId` uuid?, `Amount` numeric(14,2), `SnapshotJson` text, `IssuedAt` timestamp with time zone

### OrderEvent

What happened to an order, when and by whom.

`Id` uuid, `OrderId` uuid, `From` character varying(40)?, `To` character varying(40), `By` character varying(300), `Note` character varying(1000)?, `At` timestamp with time zone

### OrderItems

Order lines: a copy of name, price, tax and file, so later product changes never change an order.

`Id` uuid, `OrderId` uuid, `ProductId` uuid?, `VariantId` uuid?, `BookId` uuid?, `Name` character varying(300), `VariantName` character varying(300), `Sku` character varying(300), `Isbn` character varying(300)?, `CategoryName` character varying(300), `ImageUrl` character varying(300)?, `IsDigital` boolean, `DigitalFile` character varying(300)?, `WeightGrams` integer, `Quantity` integer, `UnitPrice` numeric(14,2), `UnitCost` numeric(14,2)?, `Discount` numeric(14,2), `HsnCode` character varying(300), `TaxRate` numeric(6,3), `Taxable` numeric(14,2), `Cgst` numeric(14,2), `Sgst` numeric(14,2), `Igst` numeric(14,2), `Total` numeric(14,2)

### Payments

Payments at Razorpay. No card data.

`Id` uuid, `OrderId` uuid, `Provider` character varying(300), `ProviderOrderId` character varying(300), `ProviderPaymentId` character varying(300)?, `Method` character varying(300)?, `Amount` numeric(14,2), `Refunded` numeric(14,2), `Status` character varying(40), `Error` character varying(500)?, `Live` boolean, `CreatedAt` timestamp with time zone, `CapturedAt` timestamp with time zone?

### Returns

Return requests.

`Id` uuid, `OrderId` uuid, `Reason` character varying(1000), `Status` character varying(40), `Answer` character varying(1000)?, `DecidedBy` character varying(300)?, `CreatedAt` timestamp with time zone, `DecidedAt` timestamp with time zone?

### Shipments

Parcels, out and back.

`Id` uuid, `OrderId` uuid, `Provider` character varying(300), `WarehouseId` uuid, `IsReturn` boolean, `Status` character varying(40), `ProviderOrderId` character varying(300)?, `ProviderShipmentId` character varying(300)?, `Awb` character varying(300)?, `CourierId` character varying(300)?, `CourierName` character varying(300)?, `TrackingUrl` character varying(300)?, `LabelUrl` character varying(2000)?, `ManifestUrl` character varying(2000)?, `PickupAt` timestamp with time zone?, `WeightGrams` integer, `LengthCm` numeric(14,2), `WidthCm` numeric(14,2), `HeightCm` numeric(14,2), `Cost` numeric(14,2)?, `LastError` character varying(500)?, `CreatedAt` timestamp with time zone, `DeliveredAt` timestamp with time zone?, `TrackedAt` timestamp with time zone?

### GoodsReceipt

Deliveries from suppliers.

`Id` uuid, `Number` character varying(300), `PurchaseOrderId` uuid, `By` character varying(300), `Notes` character varying(300)?, `At` timestamp with time zone

### SupplierPayment

What was paid to suppliers.

`Id` uuid, `PurchaseOrderId` uuid, `Amount` numeric(14,2), `PaidOn` date, `Reference` character varying(300), `By` character varying(300)

### BundleParts

What a set is made of.

`Id` uuid, `BundleVariantId` uuid, `PartVariantId` uuid, `Quantity` integer

### CartItems

Saved carts of signed-in customers.

`UserId` character varying(300), `VariantId` uuid, `Quantity` integer, `UpdatedAt` timestamp with time zone

### PurchaseOrderItem

Lines of an order to a supplier.

`Id` uuid, `PurchaseOrderId` uuid, `VariantId` uuid, `Quantity` integer, `Received` integer, `UnitCost` numeric(14,2)

### Reservations

Pieces kept for an order.

`Id` uuid, `OrderId` uuid, `VariantId` uuid, `WarehouseId` uuid, `Quantity` integer, `Status` character varying(40), `CreatedAt` timestamp with time zone

### Stock

Pieces per variant and warehouse: on hand, reserved, damaged.

`VariantId` uuid, `WarehouseId` uuid, `LocationId` uuid?, `OnHand` integer, `Reserved` integer, `Damaged` integer

### StockMoves

Every change of stock, never edited.

`Id` uuid, `VariantId` uuid, `WarehouseId` uuid, `Type` character varying(40), `Before` integer, `Change` integer, `After` integer, `Reference` character varying(300)?, `By` character varying(300), `Remarks` character varying(300)?, `At` timestamp with time zone

### Refunds

Money sent back.

`Id` uuid, `PaymentId` uuid, `OrderId` uuid, `Amount` numeric(14,2), `Reason` character varying(500), `ProviderRefundId` character varying(300)?, `Status` character varying(40), `Error` character varying(500)?, `By` character varying(300), `CreatedAt` timestamp with time zone, `ProcessedAt` timestamp with time zone?

### ShipmentEvent

Tracking news of a parcel.

`Id` uuid, `ShipmentId` uuid, `Key` character varying(300), `Status` character varying(40), `Words` character varying(300), `Place` character varying(300)?, `At` timestamp with time zone

### ShipmentItem

What is in a parcel.

`Id` uuid, `ShipmentId` uuid, `OrderItemId` uuid, `Quantity` integer

### GoodsReceiptItem

What arrived, and how much of it was damaged.

`Id` uuid, `GoodsReceiptId` uuid, `VariantId` uuid, `Good` integer, `Damaged` integer
