#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let mut a = array(4);
    a[0] = item(1);
    a[2] = item(5);
    a[3] = item(7);
    let mut sum = 0;
    for i in 0..a.len() {
        let element = &a[i];
        if let Some(element) = element {
            sum += element.Value;
        }
    }
    return sum;
}
fn main() { std::process::exit(Run()); }
