#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn Renew(slot: &mut Option<Box<Item>>) -> i32 { *slot = item(5); 9 }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1)]);
    // C# loads the object first, then evaluates the operand.
    let loaded = a[0].as_mut().unwrap();
    loaded.Value += Renew(&mut a[0]);
    return a[0].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
