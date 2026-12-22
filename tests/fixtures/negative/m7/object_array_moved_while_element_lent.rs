#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let a: Box<[Option<Box<Item>>]> = Box::new([item(1)]);
    let x = &a[0];
    let b = a;
    return x.as_ref().unwrap().Value + b.len() as i32;
}
fn main() { std::process::exit(Run()); }
