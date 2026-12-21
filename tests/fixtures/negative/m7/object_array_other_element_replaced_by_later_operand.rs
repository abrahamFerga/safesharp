#![allow(unused, non_snake_case)]
struct Item { Value: i32, Next: Option<Box<Item>> }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value, Next: None })) }
fn Take(slot: &mut Option<Box<Item>>) -> Option<Box<Item>> { slot.take() }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2)]);
    // C# loads the object first, then evaluates the operand.
    let loaded = a[0].as_mut().unwrap();
    loaded.Next = Take(&mut a[1]);
    return a[0].as_ref().unwrap().Next.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
