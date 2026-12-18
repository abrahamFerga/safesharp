#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2)]);
    let x = &a[0];
    a[1] = item(3);
    return x.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
