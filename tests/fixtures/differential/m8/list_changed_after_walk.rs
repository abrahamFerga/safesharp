#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn Run() -> i32 {
    let mut head = Node::default();
    head.Next = Some(Box::new(Node::default()));
    head.Next.as_mut().unwrap().Value = 2;
    let mut cursor = &mut head.Next;
    while let Some(node) = cursor {
        node.Value = node.Value * 10;
        cursor = &mut node.Next;
    }
    { let n = head.Next.as_mut().unwrap(); n.Value = n.Value + 1; }
    return head.Next.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
