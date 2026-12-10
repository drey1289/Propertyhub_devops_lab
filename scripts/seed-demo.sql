\set ON_ERROR_STOP on

-- Optional: psql -v demo_owner=owner@example.test ... -f scripts/seed-demo.sql
-- Any supplied account must already have the Owner role.
\set owner_id ''
\if :{?demo_owner}
    SELECT u."Id" AS owner_id
    FROM "AspNetUsers" AS u
    JOIN "AspNetUserRoles" AS ur ON ur."UserId" = u."Id"
    WHERE u."NormalizedEmail" = upper(:'demo_owner') AND ur."RoleId" = 'owner'
    \gset
\endif

WITH places (slot, city, postcode, street, property_type, photo) AS (
    VALUES
        (0, 'Bath',       'BA0 0ZZ', 'Lindenwood Lane', 'Detached',     0),
        (1, 'Bristol',    'BS0 0ZZ', 'Copperleaf Way',  'Detached',     1),
        (2, 'Manchester', 'M0 0ZZ',  'Alderwick Road',  'Terraced',     2),
        (3, 'London',     'W0 0ZZ',  'Juniperwick Row', 'Flat',         3),
        (4, 'Edinburgh',  'EH0 0ZZ', 'Thistlebank Walk','Terraced',     4),
        (5, 'York',       'YO0 0ZZ', 'Riverelm Court',  'Flat',         5)
), examples AS (
    SELECT n, places.*,
        CASE
            WHEN n <= 3 OR n IN (7, 9) THEN 'Sale'
            WHEN n <= 9 THEN 'Rent'
            WHEN n % 3 = 0 THEN 'Rent'
            ELSE 'Sale'
        END AS kind
    FROM generate_series(1, 100) AS numbers(n)
    JOIN places ON places.slot = (n - 1) % 6
)
INSERT INTO "Properties" (
    "Id", "OwnerId", "Address", "City", "Postcode", "Type", "Kind", "Price", "Status",
    "CreatedAt", "UpdatedAt", "Bedrooms", "Bathrooms", "Description", "DemoNumber", "DemoImage"
)
SELECT gen_random_uuid(), NULLIF(:'owner_id', ''),
    concat(CASE n WHEN 1 THEN 17 WHEN 2 THEN 8 WHEN 3 THEN 42 ELSE n + 100 END, ' ', street),
    city, postcode,
    CASE WHEN n > 9 AND n % 7 = 0 THEN 'Bungalow'
         WHEN n > 9 AND n % 5 = 0 THEN 'SemiDetached'
         ELSE property_type END,
    kind,
    CASE n WHEN 1 THEN 685000 WHEN 2 THEN 750000 WHEN 3 THEN 365000
        ELSE CASE WHEN kind = 'Rent' THEN 850 + n * 23 ELSE 180000 + n * 6100 END END,
    CASE
        WHEN n IN (7, 8, 9) OR (n > 9 AND n % 5 = 0) THEN CASE WHEN kind = 'Sale' THEN 'Sold' ELSE 'Rented' END
        WHEN n = 3 OR (n > 9 AND n % 7 = 0) THEN 'UnderOffer'
        ELSE 'Available'
    END,
    now() - (n * interval '1 day'), now(),
    CASE n WHEN 1 THEN 4 WHEN 2 THEN 4 WHEN 3 THEN 3 ELSE 1 + n % 4 END,
    CASE n WHEN 1 THEN 2 WHEN 2 THEN 3 WHEN 3 THEN 2 ELSE 1 + n % 2 END,
    'Fictional PropertyHub lab listing with a generated illustration and a deliberately invalid postcode.',
    n, photo
FROM examples
ON CONFLICT ("DemoNumber") DO NOTHING;
