#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let a: Box<[Option<Box<Item>>]> = Box::new([item(4), item(5)]);
    let x = &a[0];
    let y = &a[1];
    return x.as_ref().unwrap().Value * 10 + y.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
