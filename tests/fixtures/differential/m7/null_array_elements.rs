#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>>, Items: Option<Box<[i32]>> }
impl Node { fn Get(&self) -> i32 { self.Value } }
fn new_node() -> Box<Node> { Box::new(Node { Value: 0, Next: None, Items: None }) }
struct Holder { Item: Box<Node>, Maybe: Option<Box<Node>> }
fn new_holder() -> Holder { Holder { Item: new_node(), Maybe: None } }
fn Make(value: i32) -> Option<Box<Node>> {
    if value == 0 { None } else { Some(Box::new(Node { Value: value, Next: Some(new_node()), Items: Some(vec![0; 2].into_boxed_slice()) })) }
}
fn Read(node: &Node) -> i32 { node.Value }
fn Change(node: &mut Box<Node>) { node.Value += 1; }
fn Clear(node: &mut Option<Box<Node>>) { *node = None; }
fn Take(node: Box<Node>) -> i32 { node.Value }
fn Is(value: bool) -> bool { value }
fn Run() -> i32 {
    let items: Box<[Option<Box<Node>>]> = (0..2).map(|_| None).collect();
    return 0;
}
fn main() { std::process::exit(Run()); }
