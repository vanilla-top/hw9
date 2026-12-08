using Dapper;
using Npgsql;

public sealed class OrderRepository
{
    private readonly string _cs;

    static OrderRepository()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    public OrderRepository(string connectionString) => _cs = connectionString;

    private NpgsqlConnection Open() => new NpgsqlConnection(_cs);

    public Customer? GetCustomerByEmail(string email)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<Customer>(
            "select id, full_name, email, created_at from customers where email = @email",
            new { email });
    }

    public OrderWithItems? GetOrder(long id)
    {
        using var conn = Open();
        using var multi = conn.QueryMultiple(
            """
            select id, customer_id, created_at, status
              from orders
             where id = @id;

            select oi.product_id, p.title, oi.qty, oi.unit_price
              from order_items oi
              join products   p on p.id = oi.product_id
             where oi.order_id = @id
             order by oi.product_id;
            """,
            new { id });

        var order = multi.ReadFirstOrDefault<Order>();
        if (order is null) return null;
        var items = multi.Read<OrderItem>().ToList();
        return new OrderWithItems(order, items);
    }

    public (IReadOnlyList<Product> Items, long Total) GetProducts(
        string? search, int page, int pageSize)
    {
        page     = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var offset = (page - 1) * pageSize;
        var like   = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var where  = like is null ? "" : "where title ilike @like";

        using var conn = Open();
        using var multi = conn.QueryMultiple(
            $"""
             select count(*) from products {where};

             select id, title, price, stock
               from products
               {where}
              order by id
              limit @pageSize offset @offset;
             """,
            new { like, pageSize, offset });

        var total = multi.ReadSingle<long>();
        var items = multi.Read<Product>().ToList();
        return (items, total);
    }

    public long CreateCustomer(string fullName, string email)
    {
        using var conn = Open();
        return conn.ExecuteScalar<long>(
            "insert into customers(full_name, email) values(@fullName, @email) returning id",
            new { fullName, email });
    }

    public int UpdateProductPrice(long id, decimal price)
    {
        using var conn = Open();
        return conn.Execute(
            "update products set price = @price where id = @id",
            new { id, price });
    }

    public IReadOnlyList<ProductRevenue> GetTopProducts(DateOnly from, DateOnly to, int topN)
    {
        using var conn = Open();
        return conn.Query<ProductRevenue>(
            """
            select p.title                     as title,
                   sum(oi.qty)::bigint         as units,
                   sum(oi.qty * oi.unit_price) as revenue
              from order_items oi
              join products p on p.id = oi.product_id
              join orders   o on o.id = oi.order_id
             where o.created_at >= @from
               and o.created_at <  @to + interval '1 day'
             group by p.id, p.title
             order by revenue desc
             limit @topN;
            """,
            new
            {
                from = from.ToDateTime(TimeOnly.MinValue),
                to   = to.ToDateTime(TimeOnly.MinValue),
                topN
            }).ToList();
    }
}