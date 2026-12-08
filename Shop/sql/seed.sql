insert into customers(full_name, email) values
('Иван Петров',      'ivan.petrov@example.com'),
('Мария Иванова',    'maria.ivanova@example.com'),
('Алексей Смирнов',  'alex.smirnov@example.com'),
('Ольга Кузнецова',  'olga.kuznetsova@example.com'),
('Дмитрий Попов',    'dmitry.popov@example.com'),
('Екатерина Волкова','ekaterina.volkova@example.com'),
('Сергей Соколов',   'sergey.sokolov@example.com'),
('Анна Морозова',    'anna.morozova@example.com'),
('Павел Лебедев',    'pavel.lebedev@example.com'),
('Наталья Новикова', 'natalia.novikova@example.com');

insert into products(title, price, stock) values
('Ноутбук X1',       89990.00, 12),
('Мышь Logitech',     2490.00, 150),
('Клавиатура K380',   3990.00, 80),
('Монитор 27"',      21990.00, 25),
('Наушники BT-5',     5990.00, 60),
('Кабель USB-C',       490.00, 500),
('Внешний SSD 1TB',   8990.00, 40),
('Веб-камера HD',     3490.00, 35),
('Микрофон USB',      6990.00, 20),
('Коврик для мыши',    790.00, 300),
('Кресло офисное',   15990.00, 15),
('Стол письменный',  12990.00, 10),
('Лампа настольная',  1990.00, 70),
('Хаб USB 7-in-1',    2590.00, 90),
('Роутер AX3000',     7490.00, 30),
('Смартфон M-12',    34990.00, 22),
('Чехол силикон',      890.00, 200),
('Powerbank 20000',   3290.00, 55),
('Планшет T-8',      24990.00, 18),
('Стилус активный',   4590.00, 45);

insert into orders(customer_id, status) values
(1,'paid'), (2,'new'), (3,'shipped'), (4,'new'), (5,'paid');

insert into order_items(order_id, product_id, qty, unit_price)
select o.id, v.pid, v.qty, p.price
from (values
    (1, 1, 1),(1, 2, 2),(1, 6, 3),
    (2, 4, 1),(2, 3, 1),
    (3, 7, 1),(3, 8, 1),(3,14, 1),
    (4,16, 1),(4,17, 2),(4,18, 1),
    (5, 5, 1),(5, 9, 1)
) as v(order_id, pid, qty)
join orders   o on o.id = v.order_id
join products p on p.id = v.pid;