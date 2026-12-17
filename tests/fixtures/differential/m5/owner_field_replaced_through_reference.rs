#![allow(unused, non_snake_case)]
struct Leaf { Value: i32 }
struct Node { Leaf: Leaf }
fn Replace(leaf: &mut Leaf, value: i32) { *leaf = Leaf { Value: leaf.Value + value }; }
fn ReplaceInside(node: &mut Node) { node.Leaf = Leaf { Value: node.Leaf.Value * 2 }; Replace(&mut node.Leaf, 1); }
fn main() {
    let mut node = Node { Leaf: Leaf { Value: 3 } };
    Replace(&mut node.Leaf, 4);
    ReplaceInside(&mut node);
    ReplaceInside(&mut node);
    std::process::exit(node.Leaf.Value);
}
