use std::sync::Arc;

struct Item {
    number: i32,
    numbers: Vec<i32>,
}

impl Item {
    fn new() -> Item {
        Item { number: 0, numbers: Vec::new() }
    }
}

fn add(item: &Item, number: i32) -> i32 {
    item.number + number + item.numbers.len() as i32
}

fn reset(shared: &mut Arc<Item>) -> i32 {
    *shared = Arc::new(Item::new());
    1
}

fn main() {
    let mut shared = Arc::new(Item::new());
    println!("{}", add(&shared, reset(&mut shared)));
}
