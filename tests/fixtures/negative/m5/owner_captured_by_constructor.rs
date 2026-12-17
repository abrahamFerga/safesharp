#![allow(unused, non_snake_case)]
struct Leaf { Value: i32 }
struct Node { Leaf: Leaf }
fn main() {
    let leaf = Leaf { Value: 0 };
    let node = Node { Leaf: leaf };
    std::process::exit(node.Leaf.Value + leaf.Value);
}
