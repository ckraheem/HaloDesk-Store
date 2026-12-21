-- HaloDesk lookup: Customer (SQL ring › Lookup › Customer). A sample: point it at your own tables.
-- Select a customer number in SSMS (query window or results grid), pick the slice, and this query opens in a new
-- query window with the number filled in. Nothing runs until you press F5.
--
-- Edit this file freely: change the columns, add WHERE conditions or new tables. HaloDesk reads it each time, so changes
-- apply at once. {text} is the selected value as a quoted literal ('C-10001'); {value} leaves numbers bare;
-- {values} is the selected cells as a list for IN (...).

DECLARE @CustomerNo NVARCHAR(50) = {text};

SELECT * FROM dbo.Customers WHERE CustomerNo = @CustomerNo;

SELECT * FROM dbo.Orders
WHERE CustomerId = (SELECT CustomerId FROM dbo.Customers WHERE CustomerNo = @CustomerNo);

-- IN (not =) so a customer with more than one order does not fail with "Subquery returned more than 1 value".
SELECT * FROM dbo.OrderLines
WHERE OrderId IN (SELECT o.OrderId FROM dbo.Orders o
		JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
		WHERE c.CustomerNo = @CustomerNo);
