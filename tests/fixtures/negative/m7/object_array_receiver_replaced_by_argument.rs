#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
impl Item { fn Add(&mut self, x: i32) { self.Value += x; } }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn Renew(slot: &mut Option<Box<Item>>) -> i32 { *slot = item(5); 9 }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1)]);
    // C# loads the receiver first, then evaluates the argument.
    let receiver = a[0].as_mut().unwrap();
    receiver.Add(Renew(&mut a[0]));
    return a[0].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
