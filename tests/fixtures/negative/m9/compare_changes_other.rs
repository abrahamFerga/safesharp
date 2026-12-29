use std::cmp::Ordering;

struct Item {
    value: i32,
}

impl PartialEq for Item {
    fn eq(&self, _: &Self) -> bool {
        true
    }
}

impl PartialOrd for Item {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        other.value = 0;
        None
    }
}

fn main() {}
