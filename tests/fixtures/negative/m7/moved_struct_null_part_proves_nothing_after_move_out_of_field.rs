#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
struct Pair { First: Option<Box<Node>>, Second: Option<Box<Node>>, Number: i32 }
impl Pair {
    fn Sum(&self) -> i32 { self.Number + self.First.as_ref().map_or(0, |n| n.Value) }
    fn Add(&mut self, value: i32) { self.Number += value; self.First = node(value); }
}
fn node(value: i32) -> Option<Box<Node>> { Some(Box::new(Node { Value: value })) }
fn pair(value: i32) -> Pair { Pair { First: node(value), Second: node(-value), Number: value } }
fn Use(pair: Pair) -> i32 { pair.Sum() }
fn UseNode(node: Option<Box<Node>>) -> i32 { node.map_or(0, |n| n.Value) }
fn Look(pair: &Pair) -> i32 { pair.Sum() }
fn Change(pair: &mut Pair) { pair.Add(1); }
struct Shelf { Pair: Pair }
fn shelf() -> Shelf { Shelf { Pair: pair(1) } }
fn main() { let shelf = shelf(); let pair = shelf.Pair; if pair.First.is_none() { std::process::exit(shelf.Pair.Number); } std::process::exit(pair.Number); }
