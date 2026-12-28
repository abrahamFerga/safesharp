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

fn make<'a>() -> &'a Item {
    let shared = Arc::new(Item::new());
    &shared
}

fn main() {
    println!("{} {}", make().number, make().numbers.len());
}
