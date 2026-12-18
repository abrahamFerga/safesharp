struct Node { value: i32, next: Option<Box<Node>> }
struct Holder { item: Box<Node>, maybe: Option<Box<Node>> }

fn new() -> Box<Node> { Box::new(Node { value: 0, next: None }) }
fn read(node: &Node) -> i32 { node.value }
fn read_list(node: &Option<Box<Node>>) -> i32 { node.as_ref().map_or(0, |n| n.value) }
fn change(node: &mut Node) -> i32 { node.value += 1; node.value }
fn take(node: Box<Node>) -> i32 { node.value }
fn take_list(node: Option<Box<Node>>) -> i32 { node.map_or(0, |n| n.value) }

fn main() { let mut list = Some(new()); let mut node = &mut list; while let Some(n) = node { node = &mut n.next; } list = None; *node = Some(new()); }
