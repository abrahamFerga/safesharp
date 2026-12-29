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

fn main() {
    let mut shared = Arc::new(Item::new());
    let item = &*shared;
    shared = Arc::new(Item::new());
    println!("{} {}", item.number, shared.numbers.len());
}
