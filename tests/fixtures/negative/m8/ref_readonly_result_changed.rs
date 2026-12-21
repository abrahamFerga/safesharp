#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn View(b: &mut Box<Item>) -> &Box<Item> { b }
fn Run() -> i32 {
    let mut b = Box::new(Item { Value: 1 });
    View(&mut b).Value += 1;
    return b.Value;
}
fn main() { std::process::exit(Run()); }
