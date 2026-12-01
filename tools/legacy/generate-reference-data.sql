-- Adds synthetic data that the installer's sample data lacks to a freshly installed legacy
-- shop (SmartStoreNET 4.2, sample data on): registered customers with addresses, orders
-- with items in several states, sample tax and shipping rates for the plugins that own
-- tables, Google Merchant Center product records, and Web API keys for the admin.
--
-- Deterministic: the same install yields the same rows, so baselines are comparable.
-- Run with sqlcmd against the shop database:
--   sqlcmd -S <server> -d SmartStore -b -i generate-reference-data.sql
--     -v CustomerPassword="..." ApiPublicKey="..." ApiSecretKey="..." AdminEmail="..."
-- Values come from tools/legacy/reference-shop.env.

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @customerCount int = 60;
DECLARE @baseDate datetime2 = '2023-01-02T09:00:00';
DECLARE @storeId int = (SELECT MIN(Id) FROM Store);
DECLARE @languageId int = (SELECT MIN(Id) FROM Language WHERE Published = 1);
DECLARE @currencyCode nvarchar(5) = (SELECT TOP 1 CurrencyCode FROM Currency WHERE Id = (SELECT PrimaryStoreCurrencyId FROM Store WHERE Id = @storeId));
DECLARE @registeredRoleId int = (SELECT Id FROM CustomerRole WHERE SystemName = 'Registered');
DECLARE @password nvarchar(100) = N'$(CustomerPassword)';

IF EXISTS (SELECT 1 FROM Customer WHERE Email = 'customer0001@example.com')
    THROW 50000, 'Reference data already generated.', 1;

-- Countries the addresses and rates use.
DECLARE @countries TABLE (Idx int PRIMARY KEY, CountryId int, Iso nchar(2), City nvarchar(50), Zip nvarchar(10));
INSERT @countries
SELECT v.Idx, c.Id, v.Iso, v.City, v.Zip
FROM (VALUES (0, 'DE', N'Berlin', N'10115'), (1, 'US', N'Seattle', N'98101'), (2, 'AT', N'Wien', N'1010'), (3, 'CH', N'Zürich', N'8001')) v(Idx, Iso, City, Zip)
JOIN Country c ON c.TwoLetterIsoCode = v.Iso;
DECLARE @countryCount int = (SELECT COUNT(*) FROM @countries);
IF @countryCount = 0 THROW 50001, 'No countries found; was the shop installed?', 1;

DECLARE @firstNames TABLE (Idx int PRIMARY KEY, Name nvarchar(50));
INSERT @firstNames VALUES (0,N'Anna'),(1,N'Ben'),(2,N'Clara'),(3,N'David'),(4,N'Emma'),(5,N'Felix'),(6,N'Greta'),(7,N'Hugo'),(8,N'Ida'),(9,N'Jonas');
DECLARE @lastNames TABLE (Idx int PRIMARY KEY, Name nvarchar(50));
INSERT @lastNames VALUES (0,N'Müller'),(1,N'Schmidt'),(2,N'Smith'),(3,N'Johnson'),(4,N'Weber'),(5,N'Brown'),(6,N'Fischer');

-- Products orders may contain: published simple products with a price.
DECLARE @products TABLE (Idx int IDENTITY(0,1) PRIMARY KEY, ProductId int, Price decimal(18,4), Weight decimal(18,4));
INSERT @products (ProductId, Price, Weight)
SELECT Id, Price, Weight FROM Product
WHERE Deleted = 0 AND Published = 1 AND ProductTypeId = 5 AND Price > 0
ORDER BY Id;
DECLARE @productCount int = (SELECT COUNT(*) FROM @products);
IF @productCount = 0 THROW 50002, 'No sample products found; install with sample data.', 1;

DECLARE @i int = 1;
WHILE @i <= @customerCount
BEGIN
    DECLARE @first nvarchar(50) = (SELECT Name FROM @firstNames WHERE Idx = @i % 10);
    DECLARE @last nvarchar(50) = (SELECT Name FROM @lastNames WHERE Idx = @i % 7);
    DECLARE @email nvarchar(100) = N'customer' + RIGHT('000' + CAST(@i AS varchar(4)), 4) + N'@example.com';
    DECLARE @salt nvarchar(10) = N'ref' + RIGHT('0000' + CAST(@i AS varchar(5)), 5);
    DECLARE @created datetime2 = DATEADD(hour, @i * 7, @baseDate);
    DECLARE @countryIdx int = @i % @countryCount;
    DECLARE @countryId int, @city nvarchar(50), @zip nvarchar(10);
    SELECT @countryId = CountryId, @city = City, @zip = Zip FROM @countries WHERE Idx = @countryIdx;

    INSERT Address (FirstName, LastName, Email, Company, CountryId, City, Address1, ZipPostalCode, PhoneNumber, CreatedOnUtc)
    VALUES (@first, @last, @email, CASE WHEN @i % 5 = 0 THEN N'Reference GmbH' END, @countryId, @city,
            CAST(@i AS nvarchar(10)) + N' Reference Street', @zip, N'+49 30 ' + RIGHT('000000' + CAST(@i * 7919 AS varchar(10)), 6), @created);
    DECLARE @billingId int = SCOPE_IDENTITY();
    DECLARE @shippingId int = @billingId;
    IF @i % 4 = 0
    BEGIN
        INSERT Address (FirstName, LastName, Email, CountryId, City, Address1, ZipPostalCode, CreatedOnUtc)
        VALUES (@first, @last, @email, @countryId, @city, CAST(@i AS nvarchar(10)) + N' Delivery Lane', @zip, @created);
        SET @shippingId = SCOPE_IDENTITY();
    END

    INSERT Customer (CustomerGuid, Username, Email, Password, PasswordFormatId, PasswordSalt, IsTaxExempt, AffiliateId,
        Active, Deleted, IsSystemAccount, LastIpAddress, CreatedOnUtc, LastLoginDateUtc, LastActivityDateUtc,
        FirstName, LastName, FullName, CustomerNumber, VatNumberStatusId, TaxDisplayTypeId,
        BillingAddress_Id, ShippingAddress_Id)
    VALUES (
        CAST(HASHBYTES('MD5', @email) AS uniqueidentifier), @email, @email,
        CONVERT(nvarchar(40), HASHBYTES('SHA1', CONVERT(varchar(200), @password + @salt)), 2), 1, @salt,
        0, 0, 1, 0, 0, N'127.0.0.1', @created, @created, @created,
        @first, @last, @first + N' ' + @last, CAST(1000 + @i AS nvarchar(10)), 0, 0,
        @billingId, @shippingId);
    DECLARE @customerId int = SCOPE_IDENTITY();

    INSERT CustomerAddresses (Customer_Id, Address_Id) VALUES (@customerId, @billingId);
    IF @shippingId <> @billingId INSERT CustomerAddresses (Customer_Id, Address_Id) VALUES (@customerId, @shippingId);
    INSERT CustomerRoleMapping (CustomerId, CustomerRoleId, IsSystemMapping) VALUES (@customerId, @registeredRoleId, 0);

    -- 0, 1 or 2 orders per customer, with 1 to 3 items each.
    DECLARE @o int = 1;
    WHILE @o <= @i % 3
    BEGIN
        DECLARE @orderDate datetime2 = DATEADD(day, @o * 3, @created);
        DECLARE @n int = @i * 3 + @o;
        -- OrderStatus: 10 pending, 20 processing, 30 complete, 40 cancelled.
        DECLARE @orderStatus int = CASE @n % 4 WHEN 0 THEN 10 WHEN 1 THEN 20 WHEN 2 THEN 30 ELSE 40 END;
        -- PaymentStatus: 10 pending, 30 paid. ShippingStatus: 20 not yet shipped, 30 shipped, 40 delivered.
        DECLARE @paymentStatus int = CASE WHEN @orderStatus IN (20, 30) THEN 30 ELSE 10 END;
        DECLARE @shippingStatus int = CASE @orderStatus WHEN 30 THEN 40 WHEN 20 THEN 30 ELSE 20 END;
        DECLARE @shipping decimal(18,4) = CASE WHEN @n % 2 = 0 THEN 4.9 ELSE 0 END;

        INSERT [Order] (OrderGuid, StoreId, CustomerId, BillingAddressId, ShippingAddressId, OrderStatusId, ShippingStatusId,
            PaymentStatusId, PaymentMethodSystemName, CustomerCurrencyCode, CurrencyRate, CustomerTaxDisplayTypeId,
            OrderSubtotalInclTax, OrderSubtotalExclTax, OrderSubTotalDiscountInclTax, OrderSubTotalDiscountExclTax,
            OrderShippingInclTax, OrderShippingExclTax, OrderShippingTaxRate, PaymentMethodAdditionalFeeInclTax,
            PaymentMethodAdditionalFeeExclTax, PaymentMethodAdditionalFeeTaxRate, TaxRates, OrderTax, OrderDiscount,
            CreditBalance, OrderTotalRounding, OrderTotal, RefundedAmount, RewardPointsWereAdded, CustomerLanguageId,
            AffiliateId, CustomerIp, AllowStoringCreditCardNumber, AllowStoringDirectDebit, PaidDateUtc, ShippingMethod,
            ShippingRateComputationMethodSystemName, Deleted, CreatedOnUtc, UpdatedOnUtc, HasNewPaymentNotification,
            AcceptThirdPartyEmailHandOver)
        VALUES (CAST(HASHBYTES('MD5', @email + CAST(@o AS nvarchar(2))) AS uniqueidentifier), @storeId, @customerId,
            @billingId, @shippingId, @orderStatus, @shippingStatus, @paymentStatus,
            CASE @n % 3 WHEN 0 THEN 'Payments.Invoice' WHEN 1 THEN 'Payments.Prepayment' ELSE 'Payments.CashOnDelivery' END,
            @currencyCode, 1, 0, 0, 0, 0, 0, @shipping, @shipping, 0, 0, 0, 0, N'0:0;   ', 0, 0, 0, 0, 0, 0, 0, @languageId, 0,
            N'127.0.0.1', 0, 0, CASE WHEN @paymentStatus = 30 THEN DATEADD(hour, 2, @orderDate) END,
            CASE WHEN @shipping > 0 THEN N'By Ground' ELSE N'In-Store Pickup' END, N'Shipping.FixedRate', 0,
            @orderDate, @orderDate, 0, 0);
        DECLARE @orderId int = SCOPE_IDENTITY();

        DECLARE @k int = 0;
        WHILE @k <= @n % 3
        BEGIN
            DECLARE @productId int, @price decimal(18,4), @weight decimal(18,4);
            SELECT @productId = ProductId, @price = Price, @weight = Weight FROM @products WHERE Idx = (@n * 7 + @k * 13) % @productCount;
            DECLARE @qty int = 1 + (@n + @k) % 3;
            -- Several items may land on the same product; that is allowed in an order.
            INSERT OrderItem (OrderItemGuid, OrderId, ProductId, Quantity, UnitPriceInclTax, UnitPriceExclTax, PriceInclTax,
                PriceExclTax, TaxRate, DiscountAmountInclTax, DiscountAmountExclTax, AttributeDescription, DownloadCount,
                IsDownloadActivated, ItemWeight, ProductCost, DisplayDeliveryTime)
            VALUES (CAST(HASHBYTES('MD5', @email + CAST(@o AS nvarchar(2)) + CAST(@k AS nvarchar(2))) AS uniqueidentifier),
                @orderId, @productId, @qty, @price, @price, @price * @qty, @price * @qty, 0, 0, 0, N'', 0, 0, @weight * @qty, 0, 0);
            SET @k += 1;
        END

        UPDATE [Order] SET
            OrderNumber = CAST(Id AS nvarchar(20)),
            OrderSubtotalInclTax = t.Total, OrderSubtotalExclTax = t.Total,
            OrderTotal = t.Total + OrderShippingInclTax
        FROM [Order] CROSS APPLY (SELECT SUM(PriceInclTax) AS Total FROM OrderItem WHERE OrderId = @orderId) t
        WHERE [Order].Id = @orderId;

        INSERT OrderNote (OrderId, Note, DisplayToCustomer, CreatedOnUtc)
        VALUES (@orderId, N'Order placed (reference data).', 0, @orderDate);
        SET @o += 1;
    END
    SET @i += 1;
END

-- Sample rates for the tax and shipping plugins.
INSERT TaxRate (TaxCategoryId, CountryId, StateProvinceId, Zip, Percentage)
SELECT tc.Id, c.CountryId, 0, N'', CASE WHEN c.Iso = 'DE' THEN CASE WHEN tc.DisplayOrder = 0 THEN 19 ELSE 7 END
                                      WHEN c.Iso = 'AT' THEN 20 WHEN c.Iso = 'CH' THEN 8.1 ELSE 0 END
FROM TaxCategory tc CROSS JOIN @countries c;

INSERT ShippingByTotal (StoreId, CountryId, StateProvinceId, Zip, ShippingMethodId, [From], [To], UsePercentage,
    ShippingChargePercentage, ShippingChargeAmount, BaseCharge, MaxCharge)
SELECT 0, c.CountryId, NULL, NULL, sm.Id, r.FromTotal, r.ToTotal, 0, 0, r.Charge, 0, NULL
FROM ShippingMethod sm CROSS JOIN @countries c
CROSS JOIN (VALUES (0, 50, 6.9), (50, NULL, 0)) r(FromTotal, ToTotal, Charge);

INSERT ShippingByWeight (StoreId, CountryId, Zip, ShippingMethodId, [From], [To], UsePercentage, ShippingChargePercentage,
    ShippingChargeAmount, SmallQuantitySurcharge, SmallQuantityThreshold)
SELECT 0, c.CountryId, NULL, sm.Id, r.FromWeight, r.ToWeight, 0, 0, r.Charge, 0, 0
FROM ShippingMethod sm CROSS JOIN @countries c
CROSS JOIN (VALUES (0, 5, 4.9), (5, 1000000, 9.9)) r(FromWeight, ToWeight, Charge);

-- Google Merchant Center records for a third of the products.
INSERT GoogleProduct (ProductId, Taxonomy, Gender, AgeGroup, Color, Size, IsTouched, CreatedOnUtc, UpdatedOnUtc, Export, Multipack, IsBundle, IsAdult)
SELECT ProductId, N'Electronics', N'unisex', N'adult', N'black', N'M', 1, @baseDate, @baseDate, 1, 0, 0, 0
FROM @products WHERE Idx % 3 = 0;

-- Activate the plugin providers whose rates were added.
UPDATE Setting SET Value = 'Tax.CountryStateZip' WHERE Name = 'TaxSettings.ActiveTaxProviderSystemName';
IF @@ROWCOUNT = 0 INSERT Setting (Name, Value, StoreId) VALUES ('TaxSettings.ActiveTaxProviderSystemName', 'Tax.CountryStateZip', 0);
UPDATE Setting SET Value = 'Shipping.FixedRate,Shipping.ByTotal,SmartStore.ShippingByWeight' WHERE Name = 'ShippingSettings.ActiveShippingRateComputationMethodSystemNames';
IF @@ROWCOUNT = 0 INSERT Setting (Name, Value, StoreId) VALUES ('ShippingSettings.ActiveShippingRateComputationMethodSystemNames', 'Shipping.FixedRate,Shipping.ByTotal,SmartStore.ShippingByWeight', 0);

-- Web API keys of the admin, in the format WebApiCachingUserData reads (enabled¶public¶secret).
INSERT GenericAttribute (EntityId, KeyGroup, [Key], Value, StoreId)
SELECT Id, 'Customer', 'WebApiUserData', N'True¶$(ApiPublicKey)¶$(ApiSecretKey)', 0
FROM Customer WHERE Email = N'$(AdminEmail)';
IF @@ROWCOUNT <> 1 THROW 50003, 'Admin customer not found.', 1;

COMMIT;

SELECT
    (SELECT COUNT(*) FROM Customer WHERE Email LIKE 'customer%@example.com') AS Customers,
    (SELECT COUNT(*) FROM Address) AS Addresses,
    (SELECT COUNT(*) FROM Product WHERE Deleted = 0) AS Products,
    (SELECT COUNT(*) FROM [Order]) AS Orders,
    (SELECT COUNT(*) FROM OrderItem) AS OrderItems,
    (SELECT COUNT(*) FROM TaxRate) AS TaxRates,
    (SELECT COUNT(*) FROM ShippingByTotal) AS ShippingByTotal,
    (SELECT COUNT(*) FROM ShippingByWeight) AS ShippingByWeight,
    (SELECT COUNT(*) FROM GoogleProduct) AS GoogleProducts;
