-- HaloDesk lookup: Customers (SQL ring › Lookup › Customers). Select several customer numbers (cells of one column
-- in the results grid) and pick the slice. {values} becomes the list for IN (...). Edit this file freely.

SELECT * FROM dbo.Customers WHERE CustomerNo IN ({values});
