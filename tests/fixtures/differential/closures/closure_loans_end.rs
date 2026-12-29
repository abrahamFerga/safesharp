struct Item {
    value: i32,
}

fn take(item: Item) {
    println!("{}", item.value);
}

fn run(action: &mut dyn FnMut()) {
    action();
}

fn run_twice(action: &mut dyn FnMut()) {
    run(action);
    action();
}

fn main() {
    let mut n = 1;
    let plus_one = || n + 1;
    let plus_two = || n + 2;
    println!("{}", n + plus_one() + plus_two());

    n = 5;
    let mut increase = || n += 1;
    increase();
    let mut decrease = || n -= 2;
    decrease();
    println!("{}", n);
    run_twice(&mut || n *= 10);
    println!("{}", n);

    let mut one = || n += 1;
    let mut both = || {
        one();
        one();
    };
    both();
    one();
    println!("{}", n);

    let mut item = Item { value: 7 };
    let look = || item.value;
    println!("{}", look());
    take(item);
    item = Item { value: 8 };
    run(&mut || item.value += 1);
    take(item);

    let mut list: Vec<Item> = Vec::new();
    let mut add = |i: Item| list.push(i);
    add(Item { value: 1 });
    add(Item { value: 2 });
    println!("{}", list.len());
}
