struct Node { value: i32, next: Option<Box<Node>> }

fn append(list: &mut Option<Box<Node>>, value: i32) {
    let mut slot = list;
    while let Some(node) = slot { slot = &mut node.next; }
    *slot = Some(Box::new(Node { value, next: None }));
}

fn append_with_parameter(mut slot: &mut Option<Box<Node>>, value: i32) {
    while let Some(node) = slot { slot = &mut node.next; }
    *slot = Some(Box::new(Node { value, next: None }));
}

fn show(list: &Option<Box<Node>>) {
    let mut node = list;
    while let Some(n) = node { print!("{} ", n.value); node = &n.next; }
    println!();
}

fn main() {
    let mut list = None;
    show(&list);
    append(&mut list, 1);
    append(&mut list, 2);
    append_with_parameter(&mut list, 3);
    show(&list);
}
