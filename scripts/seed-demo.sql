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

WITH places (photo, city, postcode, street, property_type, sale_base, rent_base, description) AS (
    VALUES
        (0, 'Bath',       'BA0 0ZZ', 'Lindenwood Lane', 'Detached',     555000, 1450, 'Stone cottage with a planted front garden and deep window sills.'),
        (1, 'Bristol',    'BS0 0ZZ', 'Copperleaf Way',  'Detached',     615000, 1650, 'Contemporary timber-clad home with full-height glazing and a lawn.'),
        (2, 'Manchester', 'M0 0ZZ',  'Alderwick Road',  'Terraced',     275000, 1050, 'Victorian brick terrace with a bay window and a small front garden.'),
        (3, 'London',     'W0 0ZZ',  'Juniperwick Row', 'Flat',         495000, 1850, 'Bright flat with a large sash window and a separate sitting room.'),
        (4, 'Edinburgh',  'EH0 0ZZ', 'Thistlebank Walk','Terraced',     365000, 1350, 'Stone townhome with tall windows and a planted entrance.'),
        (5, 'York',       'YO0 0ZZ', 'Riverelm Court',  'Flat',         255000,  950, 'Modern brick apartment with large windows and access to a planted patio.'),
        (6, 'Leeds',      'LS0 0ZZ', 'Fernmere Drive',  'SemiDetached', 255000,  950, 'Bay-fronted semi-detached house with a driveway and a flower garden.'),
        (7, 'Norwich',    'NR0 0ZZ', 'Rosewick Close',  'Bungalow',     275000, 1000, 'Single-storey home with a level entrance and a generous front garden.'),
        (8, 'Birmingham', 'B0 0ZZ',  'Forgeglass Yard','Flat',         225000,  925, 'Loft-style apartment with large windows and an open living area.'),
        (9, 'Liverpool',  'L0 0ZZ',  'Hollymere Street','Terraced',    195000,  900, 'Traditional red-brick terrace with a bay window and a sheltered entrance.'),
        (10,'Sheffield',  'S0 0ZZ',  'Millthorn Fold',  'Detached',     335000, 1150, 'Detached stone home with a walled garden and small-paned windows.'),
        (11,'Portsmouth', 'PO0 0ZZ', 'Seabright Mews',  'SemiDetached', 305000, 1100, 'Coastal semi-detached home with bay windows and a low-maintenance garden.')
), distribution AS (
    -- Five groups of 24, each with nine for sale, eight to rent, four sold and three rented.
    SELECT n, (
        ARRAY[
            'Buy', 'Buy', 'Buy', 'Rent', 'Rent', 'Rent', 'Sold', 'Rented',
            'Sold', 'Rent', 'Buy', 'Rent', 'Buy', 'Rented', 'Rent', 'Buy',
            'Sold', 'Buy', 'Rent', 'Buy', 'Rented', 'Buy', 'Rent', 'Sold'
        ]
    )[1 + (n - 1) % 24] AS category
    FROM generate_series(1, 120) AS numbers(n)
), examples AS (
    SELECT distribution.*, places.*
    FROM distribution
    JOIN places ON places.photo = (n - 1 + ((n - 1) / 24) * 3) % 12
)
INSERT INTO "Properties" (
    "Id", "OwnerId", "Address", "City", "Postcode", "Type", "Kind", "Price", "Status",
    "CreatedAt", "UpdatedAt", "Bedrooms", "Bathrooms", "Description", "DemoNumber", "DemoImage", "DemoVideo"
)
SELECT gen_random_uuid(), NULLIF(:'owner_id', ''),
    concat(CASE n WHEN 1 THEN 17 WHEN 2 THEN 8 WHEN 3 THEN 42 ELSE n + 100 END, ' ', street),
    city, postcode, property_type,
    CASE WHEN category IN ('Buy', 'Sold') THEN 'Sale' ELSE 'Rent' END,
    CASE n WHEN 1 THEN 685000 WHEN 2 THEN 750000 WHEN 3 THEN 365000
        ELSE CASE WHEN category IN ('Rent', 'Rented') THEN rent_base + (n % 18) * 25
             ELSE sale_base + (n % 32) * 5000 END END,
    CASE
        WHEN category IN ('Sold', 'Rented') THEN category
        WHEN n = 3 OR n % 9 = 0 THEN 'UnderOffer'
        ELSE 'Available'
    END,
    now() - (n * interval '8 hours'), now(),
    CASE n WHEN 1 THEN 4 WHEN 2 THEN 4 WHEN 3 THEN 3
        ELSE CASE WHEN property_type = 'Flat' THEN 1 + (n / 3) % 3 ELSE 2 + (n / 3) % 3 END END,
    CASE n WHEN 1 THEN 2 WHEN 2 THEN 3 WHEN 3 THEN 2 ELSE 1 + (n / 5) % 2 END,
    'Fictional PropertyHub listing. ' || description,
    n, photo, CASE WHEN (n - 1) % 4 = 0 THEN photo END
FROM examples
ON CONFLICT ("DemoNumber") DO NOTHING;

-- Fill in the richer details for new and existing demo listings, once per listing.
UPDATE "Properties"
SET "Details" = jsonb_strip_nulls(jsonb_build_object(
        'AvailableFrom', CASE WHEN "Kind" = 'Rent' AND "Status" <> 'Rented'
            THEN CURRENT_DATE + (3 + "DemoNumber" % 28) END,
        'Deposit', CASE WHEN "Kind" = 'Rent' THEN "Price" END,
        'Furnishing', CASE WHEN "Kind" = 'Rent' THEN (ARRAY['Furnished', 'PartFurnished', 'Unfurnished'])[1 + "DemoNumber" % 3] END,
        'Tenure', CASE WHEN "Kind" = 'Sale' THEN CASE WHEN "Type" = 'Flat' THEN 'Leasehold' ELSE 'Freehold' END END,
        'CouncilTax', chr(65 + "DemoNumber" % 4),
        'EnergyRating', chr(67 + "DemoNumber" % 3),
        'FloorAreaSqFt', 320 + 190 * "Bedrooms" + 10 * ("DemoNumber" % 11),
        'KeyFeatures', concat_ws(E'\n',
            CASE WHEN "Type" = 'Flat' THEN 'Apartment with a separate living area' ELSE 'Reception room with space for dining' END,
            CASE WHEN "Bedrooms" = 0 THEN 'Open-plan studio layout'
                WHEN "Bedrooms" = 1 THEN 'One double bedroom'
                ELSE concat("Bedrooms", ' bedrooms') END,
            'Fitted kitchen with space for appliances',
            CASE WHEN "Type" = 'Flat' THEN 'Communal entrance' ELSE 'Private entrance and rear garden' END,
            'Local shops and public transport nearby',
            concat('Council tax band ', chr(65 + "DemoNumber" % 4)),
            concat('EPC rating ', chr(67 + "DemoNumber" % 3))),
        'Parking', CASE WHEN "Type" = 'Flat' THEN 'Street parking nearby' ELSE 'Space for one vehicle' END,
        'OutdoorSpace', CASE WHEN "Type" = 'Flat' THEN 'Shared outdoor area' ELSE 'Private rear garden' END,
        'Accessibility', CASE WHEN "Type" = 'Flat' THEN 'Communal entrance with steps' ELSE 'Ground-level entrance' END,
        'Utilities', 'Mains electricity, water and drainage. Ask the contact about other services and any restrictions.',
        'Broadband', 'Ask the contact about connections at the property.',
        'ContactRole', 'Agent',
        'ContactName', CASE WHEN "Kind" = 'Rent' THEN 'PropertyHub Demo Lettings' ELSE 'PropertyHub Demo Homes' END,
        'ContactPhone', concat('01632 960', lpad("DemoNumber"::text, 3, '0')),
        'ContactEmail', CASE WHEN "Kind" = 'Rent' THEN 'lettings@propertyhub.example' ELSE 'sales@propertyhub.example' END
    )),
    "Description" = CASE
        WHEN "Description" LIKE 'Fictional PropertyHub listing.%' THEN concat_ws(E'\n\n', "Description",
            CASE WHEN "Type" = 'Flat' THEN
                'The apartment has a fitted kitchen and a separate living area with space to relax or work from home.'
            ELSE
                'The reception room has space for seating and a dining table, with a fitted kitchen nearby. The garden offers room for outdoor seating.' END,
            concat('The property is in ', "City",
                ', with local shops and transport links nearby. Use the listing details to check the floor area, energy rating and outdoor space.'))
        ELSE "Description"
    END
WHERE "DemoNumber" IS NOT NULL
  AND "Details" IS NULL;
