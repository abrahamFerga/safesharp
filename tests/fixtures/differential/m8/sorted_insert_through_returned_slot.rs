#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Node { Key: i32, Next: Option<Box<Node>> }
fn Find(slot: &mut Option<Box<Node>>, key: i32) -> &mut Option<Box<Node>> {
    if slot.is_none() || slot.as_ref().unwrap().Key >= key {
        return slot;
    }
    return Find(&mut slot.as_mut().unwrap().Next, key);
}
fn Insert(head: &mut Option<Box<Node>>, key: i32) {
    let slot = Find(head, key);
    let mut node = Box::new(Node::default());
    node.Key = key;
    node.Next = slot.take();
    *slot = Some(node);
}
fn Run() -> i32 {
    let mut head: Option<Box<Node>> = None;
    Insert(&mut head, 5);
    Insert(&mut head, 2);
    Insert(&mut head, 9);
    Insert(&mut head, 5);
    Insert(&mut head, 1);
    let mut count = 0;
    let mut walk = &head;
    while let Some(node) = walk {
        count = count + 1;
        walk = &node.Next;
    }
    return count;
}
fn main() { std::process::exit(Run()); }
