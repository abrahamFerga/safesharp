struct Node { value: i32, next: Option<Box<Node>> }

fn reverse(mut list: Option<Box<Node>>) -> Option<Box<Node>> {
    let mut result = None;
    while let Some(mut node) = list {
        let rest = node.next;
        node.next = result;
        result = Some(node);
        list = rest;
    }
    result
}

fn range(count: i32) -> Option<Box<Node>> {
    let mut list = None;
    for value in (1..=count).rev() { list = Some(Box::new(Node { value, next: list })); }
    list
}

fn digits(list: &Option<Box<Node>>, before: i32) -> i32 {
    match list { None => before, Some(n) => digits(&n.next, before * 10 + n.value) }
}

fn main() {
    let mut list = range(5);
    println!("{}", digits(&list, 0));
    list = reverse(list);
    println!("{}", digits(&list, 0));
    list = reverse(reverse(list));
    println!("{}", digits(&list, 0));
}
