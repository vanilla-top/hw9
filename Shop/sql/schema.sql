drop table if exists order_items, orders, products, customers cascade;

create table customers(
    id          bigserial primary key,
    full_name   text not null,
    email       text not null unique,
    created_at  timestamptz not null default now()
);

create table products(
    id     bigserial primary key,
    title  text not null,
    price  numeric(10,2) not null check (price >= 0),
    stock  int not null check (stock >= 0)
);

create table orders(
    id           bigserial primary key,
    customer_id  bigint not null references customers(id),
    created_at   timestamptz not null default now(),
    status       text not null default 'new'
);

create table order_items(
    order_id    bigint not null references orders(id),
    product_id  bigint not null references products(id),
    qty         int not null check (qty > 0),
    unit_price  numeric(10,2) not null,
    primary key (order_id, product_id)
);

create index ix_orders_created_at on orders(created_at);
create index ix_products_title_lower on products(lower(title));