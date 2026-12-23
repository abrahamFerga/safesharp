#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Node<T> { Value: T, Spare: Option<T>, Next: Option<Box<Node<T>>> }
fn node<T>(value: T, next: Option<Box<Node<T>>>) -> Box<Node<T>> { Box::new(Node { Value: value, Spare: None, Next: next }) }
fn Length<T>(list: &Option<Box<Node<T>>>) -> i32 {
    let mut length = 0;
    let mut n = list;
    while n.is_some() { length += 1; n = &n.as_ref().unwrap().Next; }
    length
}
struct Tree<T> { Value: Option<T>, Left: Option<Box<Tree<T>>>, Right: Option<Box<Tree<T>>> }
fn Filled<T>(tree: &Option<Box<Tree<T>>>) -> i32 {
    match tree {
        None => 0,
        Some(t) => (if t.Value.is_none() { 0 } else { 1 }) + Filled(&t.Left) + Filled(&t.Right),
    }
}
fn Run() -> i32 {
    let mut items: Option<Box<Node<Box<Item>>>> = None;
    for i in 1..=4 { items = Some(node(item(i), items)); }
    let first = items.as_mut().unwrap();
    first.Spare = Some(item(50));
    first.Next.as_mut().unwrap().Value.Value = 30;
    first.Next.as_mut().unwrap().Next.as_mut().unwrap().Value = item(20);
    println!("{}", Length(&items));
    let spare = items.as_mut().unwrap().Spare.take();
    let tree = Some(Box::new(Tree { Value: Some(item(1)), Left: None, Right: Some(Box::new(Tree { Value: Some(item(2)), Left: None, Right: None })) }));
    println!("{}", Filled(&tree));
    spare.unwrap().Value
}
fn main() { std::process::exit(Run()); }
