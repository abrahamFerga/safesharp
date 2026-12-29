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

struct Holder {
    shared: Arc<Item>,
}

impl Holder {
    fn reset(&mut self) {
        self.shared = Arc::new(Item::new());
    }
}

fn main() {
    let mut holder = Holder { shared: Arc::new(Item::new()) };
    let item = &*holder.shared;
    holder.reset();
    println!("{} {}", item.number, item.numbers.len());
}
