#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Use(item: Option<Box<Item>>) -> i32 { match item { None => 0, Some(item) => item.Value } }
fn Run() -> i32 {
    let a: Box<[Option<Box<Item>>]> = Box::new([item(1)]);
    return Use(a[0]);
}
fn main() { std::process::exit(Run()); }
