#![allow(unused, non_snake_case)]
fn run() -> i32 {
    let (sender, _receiver) = std::sync::mpsc::channel::<Box<[i32]>>();
    let mut numbers: Box<[i32]> = Box::new([1, 2]);
    let span: &mut [i32] = &mut numbers[..];
    sender.send(numbers).unwrap();
    span[0] = 3;
    0
}
fn main() { std::process::exit(run()); }
