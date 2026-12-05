# Part 2: Code Review

---

## Sample 1: C# (`OrdersController`)

### Problems Found (Ranked by Severity)

#### 1. Critical (Security): SQL Injection via String Concatenation
* **Where:** `new SqlCommand("SELECT * FROM Orders WHERE CustomerName = '" + customer + "'", conn);`
* **Why it matters:** Unsanitized user input is concatenated directly into SQL. An attacker can pass `' OR 1=1 --` to dump all orders or inject stacked SQL statements to modify/drop data.
* **Fix:** Use parameterized queries (`cmd.Parameters.Add(...)`) or Entity Framework Core LINQ (which parameterizes automatically).

#### 2. Critical (Security): Hardcoded Production `sa` Credentials in Source Code
* **Where:** `"Server=prod-sql01;Database=Shop;User Id=sa;Password=P@ssw0rd123;"`
* **Why it matters:** Plaintext database credentials committed to Git expose the production database, and using the `sa` (sysadmin) account violates the Principle of Least Privilege—any breach grants full server control.
* **Fix:** Store connection strings in environment variables / Secret Manager / Azure Key Vault (`IConfiguration`), and connect with a least-privilege application user (`SELECT`, `INSERT`, `UPDATE`, `DELETE` only on required tables).

#### 3. Critical (Bug & Reliability): Swallowing All Exceptions and Returning `200 OK`
* **Where:** `catch (Exception) { return Ok(); }` in `Create`
* **Why it matters:** Database outages, constraint violations, and unexpected errors are silently hidden. Clients receive `200 OK` believing the order was saved when nothing was persisted, causing silent data loss and impossible debugging.
* **Fix:** Remove the empty `catch` block. Let ASP.NET Core's global exception handler log the exception securely and return `500 ProblemDetails` without leaking internals, and return `201 Created` (`CreatedAtAction`) on success.

#### 4. High (Performance & Reliability): Sync-over-Async (`.Result`) Causing Thread-Pool Starvation / Deadlocks
* **Where:** `new HttpClient().GetStringAsync(...).Result` and synchronous `conn.Open()`, `cmd.ExecuteReader()`, `_db.SaveChanges()`
* **Why it matters:** `.Result` blocks an ASP.NET Core request thread while waiting on network I/O. Under concurrent traffic, this exhausts the .NET thread pool, stalls the API, and risks deadlocks if a synchronization context is present.
* **Fix:** Make controller actions `async Task<ActionResult<...>>` and `await` all database and HTTP I/O with a `CancellationToken`.

#### 5. High (Performance & Reliability): Creating `new HttpClient()` Inside a Loop (Socket Exhaustion)
* **Where:** `var rate = new HttpClient().GetStringAsync(...)` inside `while (reader.Read())`
* **Why it matters:** `HttpClient` is never disposed and instantiating a new instance per order exhausts OS ephemeral TCP sockets (`TIME_WAIT` exhaustion) and ignores DNS changes.
* **Fix:** Register a typed/named client with `builder.Services.AddHttpClient(...)` and inject `IHttpClientFactory` (or a typed `ITaxClient`) via Dependency Injection.

#### 6. High (Performance): N+1 Sequential External HTTP Calls Without Timeouts or Error Handling
* **Where:** Calling `https://api.example.com/tax/{order.Id}` sequentially once per matching order row.
* **Why it matters:** If a customer has 200 orders, `Search` makes 200 sequential HTTP round-trips. A slow or failing tax API stalls or crashes the entire endpoint.
* **Fix:** Prefer a batch tax endpoint if available; otherwise bound concurrency (e.g., `SemaphoreSlim` + `Task.WhenAll`), configure timeouts/retries (e.g., `Microsoft.Extensions.Http.Resilience` / Polly), and handle non-2xx responses safely.

#### 7. High (Reliability): Undisposed `SqlConnection`, `SqlCommand`, and `SqlDataReader`
* **Where:** `conn`, `cmd`, `reader` in `Search`
* **Why it matters:** Without `using` / `await using`, unmanaged database connections remain open until garbage collection, rapidly exhausting the SQL Server connection pool under load.
* **Fix:** Use injected EF Core `ShopDbContext` (scoped & disposed automatically per HTTP request) or wrap ADO.NET objects in `await using`.

#### 8. High (Maintainability & Lifecycle): Direct Instantiation of `ShopDbContext` (`new ShopDbContext()`)
* **Where:** `private readonly ShopDbContext _db = new ShopDbContext();`
* **Why it matters:** Bypasses Dependency Injection, couples the controller to a hardcoded `DbContext` configuration, prevents unit/integration testing with a test database, and skips DI-managed disposal.
* **Fix:** Inject `ShopDbContext` (or an application service) via the controller constructor.

#### 9. Medium (Bugs & Performance): `SELECT *`, Unsafe Casting, Locale-Dependent `decimal.Parse`, and Missing Pagination
* **Where:** `SELECT *`, `(int)reader["Id"]`, `(decimal)reader["Total"]`, `decimal.Parse(rate)`, unbounded `List<Order>` return.
* **Why it matters:**
  * `SELECT *` wastes bandwidth and prevents covering indexes.
  * Direct casts crash on `DBNull` or schema differences.
  * `decimal.Parse(rate)` uses the server's current culture (e.g., `,` vs `.`) and throws on malformed responses.
  * Returning unbounded rows can trigger huge memory allocations / timeouts.
* **Fix:** Project only needed columns into DTOs, validate inputs (`customer`, `page`, `pageSize`), paginate results, and use `decimal.TryParse(rate, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedRate)`.

#### 10. Medium (Security & API Design): Over-Posting Entity in `Create(Order order)` & Missing Validation
* **Where:** `public IActionResult Create(Order order)`
* **Why it matters:** Binding the EF Core entity directly allows callers to send unexpected properties (such as `Id` or server-controlled fields like `Tax`/`CreatedAt`) and lacks explicit validation rules or `201 Created` semantics.
* **Fix:** Accept a dedicated `CreateOrderRequest` DTO with DataAnnotations validation and return `CreatedAtAction` (`201 Created`) with a response DTO.

---

### Rewritten C# Code

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Shop.Api.Controllers;

public sealed record OrderSearchResultDto(int Id, decimal Total, decimal Tax);

public sealed record CreateOrderRequest(
    [param: Required, MaxLength(120)] string CustomerName,
    [param: Range(typeof(decimal), "0.01", "1000000")] decimal Total);

public sealed record OrderDto(int Id, string CustomerName, decimal Total, decimal Tax);

public interface ITaxClient
{
    Task<decimal> GetTaxAsync(int orderId, CancellationToken cancellationToken);
}

public sealed class HttpTaxClient : ITaxClient
{
    private readonly HttpClient _httpClient;

    // Registered via builder.Services.AddHttpClient<ITaxClient, HttpTaxClient>(...)
    public HttpTaxClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<decimal> GetTaxAsync(int orderId, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync($"tax/{orderId}", cancellationToken);
        response.EnsureSuccessStatusCode();

        var rawRate = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!decimal.TryParse(rawRate, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate))
        {
            throw new InvalidOperationException($"Invalid tax response for order {orderId}.");
        }

        return rate;
    }
}

[ApiController]
[Route("api/[controller]")]
public sealed class OrdersController : ControllerBase
{
    private readonly ShopDbContext _db;
    private readonly ITaxClient _taxClient;

    public OrdersController(ShopDbContext db, ITaxClient taxClient)
    {
        _db = db;
        _taxClient = taxClient;
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<OrderSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<OrderSearchResultDto>>> Search(
        [FromQuery, Required, MaxLength(120)] string customer,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var trimmedCustomer = customer.Trim();
        if (string.IsNullOrEmpty(trimmedCustomer))
        {
            ModelState.AddModelError(nameof(customer), "Customer name cannot be blank.");
            return ValidationProblem(ModelState);
        }

        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CustomerName == trimmedCustomer)
            .OrderByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new { o.Id, o.Total })
            .ToListAsync(cancellationToken);

        // Bound concurrent outbound requests if a batch tax endpoint is unavailable.
        using var throttle = new SemaphoreSlim(5);
        var tasks = orders.Select(async order =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                var tax = await _taxClient.GetTaxAsync(order.Id, cancellationToken);
                return new OrderSearchResultDto(order.Id, order.Total, tax);
            }
            finally
            {
                throttle.Release();
            }
        });

        var results = await Task.WhenAll(tasks);
        return Ok(results);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrderDto(o.Id, o.CustomerName, o.Total, o.Tax))
            .FirstOrDefaultAsync(cancellationToken);

        return order is null
            ? NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Order not found",
                Detail = $"Order {id} was not found."
            })
            : Ok(order);
    }

    [HttpPost]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var order = new Order
        {
            CustomerName = request.CustomerName.Trim(),
            Total = request.Total
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        var dto = new OrderDto(order.Id, order.CustomerName, order.Total, order.Tax);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
}
```

---

## Sample 2: SQL Server (20M-Row Orders Query)

### Problems Found (Ranked by Severity)

#### 1. Critical (Performance): Non-SARGable Predicate `YEAR(o.OrderDate) = 2025`
* **Why it matters:** Applying the `YEAR()` function to `o.OrderDate` prevents SQL Server from using an index seek on `OrderDate`. It forces a full scan across all 20 million rows.
* **Fix:** Replace with an index-friendly half-open range: `o.OrderDate >= '2025-01-01' AND o.OrderDate < '2026-01-01'`.

#### 2. Critical (Correctness Bug & Performance): `NOT IN (SELECT OrderId FROM Refunds)`
* **Why it matters:**
  * **Silent empty result bug:** Under SQL three-valued logic, if `Refunds.OrderId` contains even one `NULL` row, `o.Id NOT IN (...)` evaluates to `UNKNOWN` for every row and returns **0 rows**.
  * **Performance:** `NOT IN` often produces poorer execution plans than `NOT EXISTS` when nullability is unknown.
* **Fix:** Use `NOT EXISTS (SELECT 1 FROM dbo.Refunds r WHERE r.OrderId = o.Id)`, which is `NULL`-safe and enables an efficient anti-semi-join.

#### 3. High (Performance & Maintainability): `SELECT *` Across Joined Tables
* **Why it matters:** Reads every column of `Orders` and `Customers` (including large text/audit columns), prevents covering indexes, forces expensive key lookups over 20M rows, creates duplicate column names (`Id`), and breaks consumers if schema columns change.
* **Fix:** Explicitly list only the columns needed by the report page.

#### 4. High (Performance & Correctness): Leading-Wildcard `LIKE '%' + @name + '%'`
* **Why it matters:** A leading `%` disables B-tree index seeks on `Customers.Name`, forcing a scan of `Customers`. Additionally, if `@name` is `NULL`, `LIKE NULL` returns zero rows; and literal `%` or `_` characters in `@name` act as unescaped wildcards.
* **Fix:**
  * If prefix matching (`@name + '%'`) satisfies the UI requirement, remove the leading `%` so an index on `Customers(Name)` can seek.
  * If true substring matching is required, keep `OrderDate` selective first, consider SQL Server **Full-Text Search** (`CONTAINS`) or trigram indexing, escape wildcard characters (`\`, `%`, `_`, `[`), and guard `@name IS NULL OR @name = ''`.

#### 5. High (Performance & Reliability): Unbounded Result Set (`ORDER BY` Without Pagination)
* **Why it matters:** Sorting and returning all matching 2025 orders without paging can cause large memory grants, TempDB spills during `ORDER BY o.OrderDate DESC`, and slow UI responses.
* **Fix:** Add pagination (`OFFSET`/`FETCH` or keyset pagination on `(OrderDate, Id)`).

#### 6. Low (Maintainability & Bug Risk): Deprecated Implicit Comma Join & Missing Schema Prefix
* **Why it matters:** `FROM Orders o, Customers c` is legacy ANSI-89 syntax where missing a `WHERE` join condition silently produces a Cartesian product (`CROSS JOIN`). Unqualified table names also add schema resolution overhead.
* **Fix:** Use explicit `INNER JOIN dbo.Customers c ON c.Id = o.CustomerId` and `dbo.` prefixes.

---

### Rewritten SQL Query

```sql
DECLARE @StartDate date = '2025-01-01';
DECLARE @EndDate   date = '2026-01-01';
DECLARE @SafeName  nvarchar(200) =
    REPLACE(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(@name)), N'\', N'\\'), N'%', N'\%'), N'_', N'\_'), N'[', N'\[');

SELECT
    o.Id AS OrderId,
    o.OrderDate,
    o.Total,
    c.Id AS CustomerId,
    c.Name AS CustomerName
FROM dbo.Orders AS o
INNER JOIN dbo.Customers AS c
    ON c.Id = o.CustomerId
WHERE o.OrderDate >= @StartDate
  AND o.OrderDate <  @EndDate
  AND (@SafeName IS NULL OR @SafeName = N'' OR c.Name LIKE N'%' + @SafeName + N'%' ESCAPE N'\')
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.Refunds AS r
      WHERE r.OrderId = o.Id
  )
ORDER BY o.OrderDate DESC, o.Id DESC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
```

*(Note: For deep pagination on 20M rows, keyset pagination `WHERE (o.OrderDate < @LastOrderDate OR (o.OrderDate = @LastOrderDate AND o.Id < @LastOrderId))` avoids scanning skipped rows.)*

---

### Indexes to Consider

1. **Covering index on `dbo.Orders` for the 2025 date range and sort order:**
   ```sql
   CREATE NONCLUSTERED INDEX IX_Orders_OrderDate_Id
   ON dbo.Orders (OrderDate DESC, Id DESC)
   INCLUDE (CustomerId, Total);
   ```
   *Supports the SARGable `OrderDate` range seek, preserves `ORDER BY o.OrderDate DESC, o.Id DESC` without a TempDB sort spill, and avoids key lookups for `CustomerId` and `Total`.*

2. **Index on `dbo.Refunds(OrderId)`:**
   ```sql
   CREATE NONCLUSTERED INDEX IX_Refunds_OrderId
   ON dbo.Refunds (OrderId);
   ```
   *Makes the `NOT EXISTS` anti-semi-join an index seek (or skip if already the PK/unique index).*

3. **Index on `dbo.Customers(Name)` (or Full-Text Index):**
   ```sql
   CREATE NONCLUSTERED INDEX IX_Customers_Name
   ON dbo.Customers (Name)
   INCLUDE (Id);
   ```
   *Enables fast index seeks if prefix search (`@name + '%'`, without leading `%`) is acceptable; if arbitrary `%substring%` search across a huge `Customers` table is required, add a **SQL Server Full-Text Index** on `dbo.Customers(Name)` and query with `CONTAINS`.*
