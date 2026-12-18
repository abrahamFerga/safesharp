#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let a: Box<[Option<Box<Item>>]> = Box::new([item(2), None, item(3)]);
    let b: Box<[Option<Box<Item>>]> = Box::new([item(10)]);
    let mut n = 0;
    for element in a.iter() {
        if let Some(element) = element {
            n = n * 10 + element.Value;
        }
    }
    return n + b[0].as_ref().unwrap().Value + b.len() as i32;
}
fn main() { std::process::exit(Run()); }
