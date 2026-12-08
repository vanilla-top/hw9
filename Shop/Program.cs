using System.Data;
using System.Diagnostics;
using Dapper;
using Npgsql;

var cs = "Host=localhost;Port=5432;Database=books_db;Username=admin;Password=1234";

var repo = new OrderRepository(cs);

Console.WriteLine("=== чтение ===");
Console.WriteLine(repo.GetCustomerByEmail("ivan.petrov@example.com")?.FullName ?? "<not found>");

var ord = repo.GetOrder(1);
if (ord is not null)
    Console.WriteLine($"Order #{ord.Order.Id}: {ord.Items.Count} pos., " +
                      $"{ord.Items.Sum(i => i.Qty * i.UnitPrice):N2}");

var (items, total) = repo.GetProducts("мышь", page: 1, pageSize: 10);
Console.WriteLine($"products: {items.Count} / total={total}");

Console.WriteLine("=== запись ===");
var newId = repo.CreateCustomer("Тест Тестов", $"test-{Guid.NewGuid():N}@example.com");
Console.WriteLine($"created customer id={newId}");

var rows = repo.UpdateProductPrice(1, 91990.00m);
Console.WriteLine($"updated rows={rows}");

Console.WriteLine("=== аналитика ===");
var top = repo.GetTopProducts(
    DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1)),
    DateOnly.FromDateTime(DateTime.UtcNow),
    topN: 5);
foreach (var t in top)
    Console.WriteLine($"{t.Title,-20} units={t.Units,5}  revenue={t.Revenue,12:N2}");

Console.WriteLine("=== бонус: batch vs loop ===");
await BenchmarkBatchInsertAsync(cs);        // ← было (cs, orderId: 1)

Console.WriteLine("=== бонус: PlaceOrder Serializable ===");
var placedId = await PlaceOrderAsync(cs, customerId: 1,
    new (long, int)[] { (2, 5), (6, 10), (14, 1) });
Console.WriteLine($"placed order id={placedId}");

// ============================================================
// Бонус 2: батч на 1000 позиций (во временную таблицу без PK)
// ============================================================
static async Task BenchmarkBatchInsertAsync(string cs)
{
    const int n = 1000;

    // 1) Наивный цикл — 1000 отдельных round-trip'ов
    await using (var c = new NpgsqlConnection(cs))
    {
        await c.OpenAsync();
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecuteAsync(
            "create temp table bench_items(order_id bigint, product_id bigint, qty int, unit_price numeric) on commit drop",
            transaction: tx);

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < n; i++)
            await c.ExecuteAsync(
                "insert into bench_items(order_id, product_id, qty, unit_price) values(@orderId, @productId, 1, 0)",
                new { orderId = 1L, productId = (long)((i % 20) + 1) }, tx);
        sw.Stop();
        Console.WriteLine($"  loop  1000 inserts: {sw.ElapsedMilliseconds} ms");
        await tx.RollbackAsync();
    }

    // 2) Один батч через unnest + массивы — один round-trip
    await using (var c = new NpgsqlConnection(cs))
    {
        await c.OpenAsync();
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecuteAsync(
            "create temp table bench_items(order_id bigint, product_id bigint, qty int, unit_price numeric) on commit drop",
            transaction: tx);

        var pids = Enumerable.Range(0, n).Select(i => (long)((i % 20) + 1)).ToArray();
        var qtys = Enumerable.Repeat(1, n).ToArray();
        var prs  = Enumerable.Repeat(0m, n).ToArray();

        var sw = Stopwatch.StartNew();
        await c.ExecuteAsync(
            """
            insert into bench_items(order_id, product_id, qty, unit_price)
            select @orderId, unnest(@pids)::bigint, unnest(@qtys)::int, unnest(@prs)::numeric
            """,
            new { orderId = 1L, pids, qtys, prs }, tx);
        sw.Stop();
        Console.WriteLine($"  batch 1000 inserts: {sw.ElapsedMilliseconds} ms");
        await tx.RollbackAsync();
    }
}

// ============================================================
// Бонус 3: PlaceOrder на Serializable + ретраи
// ============================================================
static async Task<long> PlaceOrderAsync(string cs, long customerId,
                                        IReadOnlyList<(long ProductId, int Qty)> items)
{
    const int maxAttempts = 5;
    for (int attempt = 1; ; attempt++)
    {
        try
        {
            return await PlaceOrderOnceAsync(cs, customerId, items);
        }
        catch (PostgresException ex) when
            (ex.SqlState is "40001" or "40P01" && attempt < maxAttempts)
        {
            // 40001 — serialization_failure, 40P01 — deadlock_detected
            await Task.Delay(TimeSpan.FromMilliseconds(50 * Math.Pow(2, attempt)));
        }
    }
}

static async Task<long> PlaceOrderOnceAsync(string cs, long customerId,
                                            IReadOnlyList<(long ProductId, int Qty)> items)
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync(IsolationLevel.Serializable);

    var sorted = items.OrderBy(i => i.ProductId).ToList();
    var priceStock = new Dictionary<long, (decimal Price, int Stock)>();

    foreach (var (pid, _) in sorted)
    {
        var row = await conn.QuerySingleOrDefaultAsync<(decimal Price, int Stock)?>(
            "select price, stock from products where id = @pid for update",
            new { pid }, tx);
        if (row is null) throw new InvalidOperationException($"product {pid} not found");
        priceStock[pid] = row.Value;
    }

    foreach (var (pid, qty) in sorted)
        if (priceStock[pid].Stock < qty)
            throw new InvalidOperationException($"not enough stock for {pid}");

    var orderId = await conn.ExecuteScalarAsync<long>(
        "insert into orders(customer_id, status) values(@customerId, 'new') returning id",
        new { customerId }, tx);

    foreach (var (pid, qty) in sorted)
    {
        await conn.ExecuteAsync(
            """
            insert into order_items(order_id, product_id, qty, unit_price)
            values(@orderId, @pid, @qty, @price)
            """,
            new { orderId, pid, qty, price = priceStock[pid].Price }, tx);

        await conn.ExecuteAsync(
            "update products set stock = stock - @qty where id = @pid",
            new { pid, qty }, tx);
    }

    await tx.CommitAsync();
    return orderId;
}