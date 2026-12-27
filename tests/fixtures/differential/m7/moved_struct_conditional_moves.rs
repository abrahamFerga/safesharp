#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
#[derive(Default)]
struct Item { Node: Option<Box<Node>>, Other: Option<Box<Node>>, Name: Option<String> }
fn node(value: i32) -> Option<Box<Node>> { Some(Box::new(Node { Value: value })) }
fn item(value: i32) -> Item { Item { Node: node(value), Other: node(-value), Name: Some(format!("item {}", value)) } }
impl Item { fn Sum(&self) -> i32 { self.Node.as_ref().map_or(0, |n| n.Value) * 2 + self.Other.as_ref().map_or(0, |n| n.Value) } }
fn Use(item: Item) -> i32 { item.Sum() }
fn UseNode(node: Option<Box<Node>>) -> i32 { node.map_or(1000, |n| n.Value) }
fn OnOnePath(i: i32) -> i32 { let item = item(i); if i % 2 == 0 { return Use(item); } i }
fn NotUsedAfter(i: i32) -> i32 { let item = item(i); let mut result = 0; if i > 1 { result = Use(item); } result + i }
fn PartOnOnePath(item: Item, i: i32) -> i32 {
    let mut result = item.Sum();
    if i % 2 == 0 { result += UseNode(item.Node); }
    if i % 3 == 0 { result += UseNode(item.Other); }
    result + item.Name.as_deref().unwrap_or("").len() as i32
}
fn PutBack(mut item: Item, replace: bool) -> Item { if replace { Use(item); item = self::item(50); } item }
fn PartPutBack(mut item: Item, i: i32) -> Item {
    if i == 1 { UseNode(item.Node); item.Node = None; }
    else if i == 2 { let node = item.Node; item.Node = item.Other; item.Other = node; }
    else { item.Other = None; }
    item
}
fn Choose(first: bool, a: Item, b: Item) -> Item { if first { a } else { b } }
fn InCondition(item: Item, ask: bool) -> i32 { if ask && Use(item) > 5 { return 1; } if ask { 2 } else { 3 } }
fn BySwitch(mut item: Item, i: i32) -> i32 {
    match i {
        0 => return Use(item),
        1 => { let mut moved = item; moved.Node = None; return moved.Sum(); }
        2 => { item = Item::default(); }
        _ => { item.Name = item.Name.map(|n| n + "?"); }
    }
    item.Sum() + item.Name.as_deref().unwrap_or("").len() as i32 * 100
}
fn main() {
    for i in 0..7 { print!("{} {} {} {}\r\n", OnOnePath(i), NotUsedAfter(i), PartOnOnePath(item(i), i), BySwitch(item(i), i)); }
    for i in 0..2 { Choose(i == 0, item(4), PutBack(item(3), i == 1)); InCondition(item(3), i == 0); }
    for i in 1..4 { print!("{}\r\n", PartPutBack(item(6), i).Sum()); }
}
