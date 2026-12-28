use std::cmp::Ordering;

struct Item {
    count: i32,
}

impl PartialEq for Item {
    fn eq(&self, _: &Self) -> bool {
        true
    }
}

impl PartialOrd for Item {
    fn partial_cmp(&self, _: &Self) -> Option<Ordering> {
        self.count += 1;
        None
    }
}

fn main() {}
