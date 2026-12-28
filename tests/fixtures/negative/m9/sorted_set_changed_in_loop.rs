use std::collections::BTreeSet;

fn main() {
    let mut items = BTreeSet::from([1, 2]);
    for item in &items {
        items.remove(item);
    }
}
