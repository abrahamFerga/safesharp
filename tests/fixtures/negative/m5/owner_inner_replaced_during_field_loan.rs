#![allow(unused, non_snake_case)]
struct Leaf { Value: i32 }
struct Node { Leaf: Leaf }
fn main() {
    let mut node = Node { Leaf: Leaf { Value: 0 } };
    let r = &node.Leaf.Value;
    node.Leaf = Leaf { Value: 0 };
    std::process::exit(*r);
}
