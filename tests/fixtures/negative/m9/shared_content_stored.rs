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
    let shared = Arc::new(Item::new());
    let mut items: Vec<Item> = Vec::new();
    items.push(*shared);
    println!("{} {}", items[0].number, items[0].numbers.len());
}
