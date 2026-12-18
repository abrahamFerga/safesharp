struct Node { value: i32, next: Option<Box<Node>> }

fn insert(list: Option<Box<Node>>, value: i32) -> Box<Node> {
    match list {
        Some(mut node) if node.value < value => {
            node.next = Some(insert(node.next.take(), value));
            node
        }
        rest => Box::new(Node { value, next: rest }),
    }
}

fn remove_odd(list: Option<Box<Node>>) -> Option<Box<Node>> {
    let mut node = list?;
    node.next = remove_odd(node.next);
    if node.value % 2 == 0 { return Some(node); }
    let rest = node.next;
    rest
}

fn main() {
    let mut list = None;
    let mut value = 7;
    for _ in 0..10 { value = value * 5 % 23; list = Some(insert(list, value)); }
    list = remove_odd(list);
    println!("{}", list.is_none());
}
