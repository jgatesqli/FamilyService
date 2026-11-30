-- Starter recipes for a fresh install: a few basic mains plus generic sides for building meal plans
-- and shopping lists. Safe to run more than once: each recipe has a fixed Id and is skipped if it
-- already exists (edits made in the app are kept).
--
--   docker compose exec -T db psql -U family -d family_organizer < deployment/seed-recipes.sql
--
-- To add a recipe, copy a block, give it a new Id (next number in the 5eed... series) and adjust.

BEGIN;

-- ---- Mains -----------------------------------------------------------------------------------

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000001', 'Spaghetti', 'Spaghetti noodles with jarred sauce.', 4, 5, 20,
    ARRAY[
      'Bring a large pot of salted water to a boil.',
      'Cook the spaghetti until tender, about 9-11 minutes, then drain.',
      'Meanwhile, warm the sauce in a saucepan over medium-low heat.',
      'Toss the noodles with the sauce, or serve the sauce on top.'
    ],
    'Goes well with garlic bread, a side salad or mixed vegetables.',
    ARRAY['main', 'pasta', 'quick'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'lb',  'spaghetti',   NULL),
  (1, 1::numeric, 'jar', 'pasta sauce', '24 oz')
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000002', 'Burgers', 'Cheeseburgers with lettuce and tomato.', 4, 10, 15,
    ARRAY[
      'Heat a grill or skillet to medium-high.',
      'Cook the patties 4-5 minutes per side, until 160°F inside.',
      'Add a slice of cheddar to each patty for the last minute and cover to melt.',
      'Toast the buns if you like, then build with lettuce and sliced tomato.'
    ],
    'Goes well with fries or tater tots.',
    ARRAY['main', 'grill'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 4::numeric, NULL,    'burger patties',  NULL),
  (1, 4::numeric, NULL,    'hamburger buns',  NULL),
  (2, 4::numeric, 'slice', 'cheddar cheese',  NULL),
  (3, 1::numeric, 'head',  'lettuce',         NULL),
  (4, 1::numeric, NULL,    'tomato',          'sliced')
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000003', 'Marinated Chicken', 'Chicken breasts in your favorite bottled marinade.', 4, 10, 20,
    ARRAY[
      'Put the chicken in a zip-top bag or dish and cover it with the marinade.',
      'Refrigerate for at least 30 minutes (up to overnight).',
      'Grill or bake at 400°F until the chicken reaches 165°F inside, about 20 minutes.',
      'Rest for 5 minutes, then slice and serve.'
    ],
    'Any marinade works (teriyaki, Italian, BBQ). Goes well with Pasta Roni or mixed vegetables.',
    ARRAY['main', 'chicken', 'grill'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 3::numeric, NULL,     'chicken breasts', NULL),
  (1, 1::numeric, 'bottle', 'marinade',        'any kind')
) AS v(sort, qty, unit, name, note);

-- ---- Sides -----------------------------------------------------------------------------------

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000101', 'French Fries', 'Frozen fries, oven or air fryer.', 4, 2, 20,
    ARRAY[
      'Bake or air fry the fries following the package directions until crisp.',
      'Season with salt and serve.'
    ],
    NULL, ARRAY['side'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'bag', 'frozen french fries', NULL)
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000102', 'Tater Tots', 'Frozen tater tots, oven or air fryer.', 4, 2, 20,
    ARRAY[
      'Bake or air fry the tots following the package directions until crisp.',
      'Season with salt and serve.'
    ],
    NULL, ARRAY['side'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'bag', 'frozen tater tots', NULL)
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000103', 'Pasta Roni', 'Boxed Pasta Roni, any flavor.', 4, 2, 15,
    ARRAY[
      'Prepare following the box directions (usually water, milk and butter).',
      'Let stand a few minutes to thicken before serving.'
    ],
    'Check the box for the milk and butter amounts.', ARRAY['side', 'pasta', 'quick'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'box', 'Pasta Roni', 'any flavor'),
  (1, NULL,       NULL,  'milk',       NULL),
  (2, NULL,       NULL,  'butter',     NULL)
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000104', 'Mixed Vegetables', 'Frozen mixed vegetables.', 4, 2, 8,
    ARRAY[
      'Microwave or steam the vegetables following the package directions.',
      'Toss with a little butter, salt and pepper.'
    ],
    NULL, ARRAY['side', 'vegetable', 'quick'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'bag', 'frozen mixed vegetables', NULL),
  (1, NULL,       NULL,  'butter',                  NULL)
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000105', 'Garlic Bread', 'Frozen garlic bread or Texas toast.', 4, 2, 10,
    ARRAY[
      'Bake following the package directions until golden.'
    ],
    NULL, ARRAY['side', 'quick'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'box', 'frozen garlic bread', NULL)
) AS v(sort, qty, unit, name, note);

WITH r AS (
  INSERT INTO "Recipe" ("Id", "Name", "Description", "Servings", "PrepMinutes", "CookMinutes", "Instructions", "Notes", "Categories", "IsFavorite", "CreatedAtUtc", "UpdatedAtUtc")
  VALUES ('5eed0000-0000-4000-8000-000000000106', 'Side Salad', 'Bagged salad with dressing.', 4, 5, NULL,
    ARRAY[
      'Empty the salad into a bowl.',
      'Serve with dressing on the side.'
    ],
    NULL, ARRAY['side', 'vegetable', 'quick'], false, now(), now())
  ON CONFLICT ("Id") DO NOTHING
  RETURNING "Id"
)
INSERT INTO "RecipeIngredient" ("Id", "RecipeId", "SortOrder", "Quantity", "Unit", "Name", "Note")
SELECT gen_random_uuid(), r."Id", v.sort, v.qty, v.unit, v.name, v.note
FROM r, (VALUES
  (0, 1::numeric, 'bag',    'salad mix',      NULL),
  (1, 1::numeric, 'bottle', 'salad dressing', 'any kind')
) AS v(sort, qty, unit, name, note);

COMMIT;
