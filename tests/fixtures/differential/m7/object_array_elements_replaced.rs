#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let mut a = array(2);
    a[0] = item(1);
    a[0] = item(2);
    a[1] = item(3);
    a[1] = None;
    a[1] = item(4);
    return a[0].as_ref().unwrap().Value * 10 + a[1].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
