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
    let mut item = Item::new();
    let shared = Arc::new(item);
    item.number = 1;
    println!("{} {}", shared.number, shared.numbers.len());
}
