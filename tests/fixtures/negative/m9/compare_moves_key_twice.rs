use std::collections::HashMap;

#[derive(PartialEq, Eq, Hash)]
struct Item {
    value: i32,
}

fn main() {
    let mut items = HashMap::new();
    let item = Item { value: 0 };
    items.insert(item, 1);
    items.insert(item, 2);
}
