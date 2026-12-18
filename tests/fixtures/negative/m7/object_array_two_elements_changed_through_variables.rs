#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2)]);
    let x = &mut a[0];
    let y = &mut a[1];
    x.as_mut().unwrap().Value = 5;
    y.as_mut().unwrap().Value = 6;
    return x.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
