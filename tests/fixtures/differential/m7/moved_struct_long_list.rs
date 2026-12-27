#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Link { Node: Option<Box<Node>>, Weight: i32 }
struct Node { Value: i32, Next: Link }
fn Build(count: i32) -> Link {
    let mut list = Link::default();
    for i in 0..count {
        let weight = list.Weight + i % 3;
        list = Link { Node: Some(Box::new(Node { Value: i, Next: list })), Weight: weight };
    }
    list
}
fn Consume(mut list: Link) -> i64 {
    let mut sum = 0;
    while let Some(node) = list.Node {
        sum += (node.Value + list.Weight) as i64;
        let next = node.Next;
        list = next;
    }
    sum
}
fn main() {
    let mut list = Build(100);
    print!("{}\r\n", Consume(list));
    list = Build(100);
    list = Link::default();
    print!("{}\r\n", list.Node.is_none());
}
