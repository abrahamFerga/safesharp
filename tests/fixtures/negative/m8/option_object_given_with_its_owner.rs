struct Node { value: i32, next: Option<Box<Node>> }

fn clear(owner: &mut Node, value: &mut i32) -> i32 {
    owner.next = None;
    *value = 5;
    *value
}

fn main() {
    let mut node = Node { value: 1, next: Some(Box::new(Node { value: 2, next: None })) };
    let code = if let Some(next) = &mut node.next { clear(&mut node, &mut next.value) } else { 0 };
    std::process::exit(code);
}
