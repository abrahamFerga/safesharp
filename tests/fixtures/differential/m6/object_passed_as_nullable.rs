struct Node { value: i32, next: Option<Box<Node>> }

fn sum(node: Option<&Box<Node>>) -> i32 { node.map_or(0, |n| n.value + sum(n.next.as_ref())) }

fn main() {
    let mut node = Box::new(Node { value: 1, next: None });
    node.next = Some(Box::new(Node { value: 2, next: None }));
    let mut right = Box::new(Node { value: 20, next: None });
    println!("{}", sum(Some(&node)));
    let shared = Some(&node);
    println!("{}", shared.map_or(0, |n| n.value));
    right.next = Some(node);
    println!("{}", sum(Some(&right)));
}
