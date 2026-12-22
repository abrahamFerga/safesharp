#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn View(a: &mut Box<[Option<Box<Item>>]>) -> &Box<[Option<Box<Item>>]> { a }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2)]);
    for w in View(&mut a).iter() {
        w.as_mut().unwrap().Value += 1;
    }
    return a[0].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
