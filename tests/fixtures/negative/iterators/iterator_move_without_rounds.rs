struct Item {
    value: i32,
}

fn rounds() -> impl Iterator<Item = i32> {
    std::iter::empty()
}

fn take(item: Item) {
    println!("{}", item.value);
}

fn main() {
    let item = Item { value: 1 };
    for _ in rounds() {
        take(item);
    }
}
